# ============================================================
#  SigXorVoice - build / release entry point
#  Run `make` (or `make help`) for the target list.
#
#  KEEP THIS FILE PURE ASCII. GNU Make on Windows transcodes
#  non-ASCII text read from the makefile, so UTF-8 comments and
#  strings come out as mojibake in `make help`.
#  Check: LC_ALL=C grep -c '[^ -~	]' Makefile    # must be 0
# ============================================================

# --- Windows shell bootstrap (do not remove) -----------------------------
ifeq ($(OS),Windows_NT)
  sp       := $(subst ,, )
  GIT_ROOT := $(patsubst %/cmd,%,$(firstword $(filter %/cmd,$(subst ;, ,$(subst \,/,$(PATH))))))
  ifeq ($(wildcard $(GIT_ROOT)/usr/bin/sh.exe),)
    GIT_ROOT := $(firstword $(foreach d,C:/Program$(sp)Files/Git C:/Program$(sp)Files$(sp)(x86)/Git,\
                  $(if $(wildcard $(d)/usr/bin/sh.exe),$(d))))
  endif
  ifneq ($(GIT_ROOT),)
    PATH_SEP := $(if $(findstring ;,$(PATH)),;,:)
    SHELL    := $(GIT_ROOT)/usr/bin/sh.exe
    export PATH := $(GIT_ROOT)/usr/bin$(PATH_SEP)$(PATH)
  endif
endif

# ============================================================
#  CONFIG
# ============================================================
APP_ID      := SigXorVoice
CSPROJ      := SigXorVoice/SigXorVoice.csproj
RUNTIME     := win-x64

PUBLISH_DIR := publish/$(RUNTIME)

VER := $(strip $(file <VERSION))

PS ?= $(if $(wildcard C:/Program$(sp)Files/PowerShell/7/pwsh.exe),pwsh,powershell)

CONFIG ?= Release
ARGS   ?=
INSTALLER_ARGS ?=
BUMP_ARGS ?=

# ============================================================
.DEFAULT_GOAL := help

.PHONY: help build run test publish installer bump-version verify release clean stop-app

help:
	@echo "SigXorVoice - available commands"
	@echo "$(if $(VER),  current version: $(VER),[warn] VERSION file missing)"
	@echo ""
	@echo "  make build        Build the solution ($(CONFIG))"
	@echo "  make run          Run the WPF app (Debug)"
	@echo "  make test         Run the xunit suite"
	@echo "  make publish      Single-file publish -> $(PUBLISH_DIR)/"
	@echo "  make installer    NSIS setup -> publish/installer/ (runs publish, needs makensis)"
	@echo "  make bump-version Bump version (VERSION + csproj + CHANGELOG)"
	@echo "  make verify       Check VERSION / csproj / CHANGELOG agree"
	@echo "  make release      verify, then tag v<VER> and push"
	@echo "  make clean        Remove build output"
	@echo ""
	@echo "  CONFIG overrides the build configuration (default: Release)"
	@echo "  make bump-version BUMP_ARGS=\"-Part minor\"   choose version bump (default: patch)"

STOP_CONFIG ?=

stop-app:
	@$(PS) -NoProfile -ExecutionPolicy Bypass -File scripts/stop-app.ps1 $(if $(STOP_CONFIG),-Configuration $(STOP_CONFIG))

build: stop-app
	@dotnet build SigXorVoice.slnx -c $(CONFIG) --nologo

run: STOP_CONFIG=Debug
run: stop-app
	@dotnet run --project $(CSPROJ) -c Debug -- $(ARGS)

test:
	@dotnet test SigXorVoice.Tests/SigXorVoice.Tests.csproj -c $(CONFIG) --nologo

publish: stop-app
	@$(PS) -NoProfile -ExecutionPolicy Bypass -File scripts/publish.ps1 -Configuration $(CONFIG) -Runtime $(RUNTIME) $(ARGS)
	@echo "[ok] published -> $(PUBLISH_DIR)"

installer: publish
	@$(PS) -NoProfile -ExecutionPolicy Bypass -File scripts/build-installer.ps1 $(INSTALLER_ARGS)
	@echo "[ok] installer -> publish/installer"

bump-version:
	@$(PS) -NoProfile -ExecutionPolicy Bypass -File scripts/bump-version.ps1 $(BUMP_ARGS)

verify:
	@$(PS) -NoProfile -ExecutionPolicy Bypass -File scripts/verify-version.ps1 $(ARGS)

# Outward-facing and hard to undo: pushes the tag.
release: verify
	@git diff --quiet && git diff --cached --quiet || { echo "[error] working tree is dirty - commit the version bump first"; exit 1; }
	@git rev-parse -q --verify "refs/tags/v$(VER)" >/dev/null && { echo "[error] tag v$(VER) already exists"; exit 1; } || true
	@git tag -a "v$(VER)" -m "$(APP_ID) v$(VER)"
	@echo "[ok] tagged v$(VER)"
	@git push origin "v$(VER)"
	@echo "[ok] pushed v$(VER)"

clean:
	@rm -rf SigXorVoice/bin SigXorVoice/obj SigXorVoice.Tests/bin SigXorVoice.Tests/obj \
		bin obj "$(PUBLISH_DIR)" publish
	@echo "[ok] cleaned build output"
