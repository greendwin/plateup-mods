# PlateUp Mod Loader – build & deploy helper.
#
#   make                 same as `make build`
#   make build           build + zip ready for a release (dist\PlateUpModLoader-<version>.zip)
#   make test            run the unit tests (no game needed)
#   make check-refs      check that the game has every API the DLL uses (part of build and deploy)
#   make deploy          build + copy to $(GAME_DIR)\Mods\PlateUpModLoader
#   make clean           remove build output
#
# Machine-specific paths live in local.mk (git-ignored). Start from local.mk.example:
#   cp local.mk.example local.mk     then set GAME_DIR (and optionally DOTNET)
# Command-line overrides still win:  make GAME_DIR="E:/Games/PlateUp/PlateUp"   make CONFIG=Debug
# Recipes only call dotnet and powershell, so they work whether make uses sh or cmd.

-include local.mk

CONFIG     ?= Release

# .NET SDK: `dotnet` from PATH unless DOTNET is set (local.mk or command line).
DOTNET     ?= dotnet

# Editors (e.g. VS Code C# Dev Kit) export variables that inject their own MSBuild targets into every
# build started from their terminal. Those targets may need a newer SDK than the one building, so keep
# command-line builds independent of the editor.
unexport CustomAfterMicrosoftCommonTargets CustomBeforeMicrosoftCommonTargets EnableProjectDataOnBuild CSDEVKIT_PROJECTDATA_TASKS_ASSEMBLY

PROJECT    := PlateUpModLoader/PlateUpModLoader.csproj
# Single source of truth for the version (csproj, Mod.Version and the zip name).
VERSION    := $(strip $(file < version.txt))
DLL        := PlateUpModLoader/bin/$(CONFIG)/netstandard2.1/PlateUpModLoader.dll
MOD_DIR    := $(GAME_DIR)/Mods/PlateUpModLoader
DIST_DIR   := dist
STAGE_DIR  := $(DIST_DIR)/stage
ZIP        := $(DIST_DIR)/PlateUpModLoader-$(VERSION).zip

PS := powershell -NoProfile -ExecutionPolicy Bypass -Command

.PHONY: all build compile check-refs deploy clean check-gamedir test

all: build

check-gamedir:
ifeq ($(strip $(GAME_DIR)),)
	$(error GAME_DIR is not set. Copy local.mk.example to local.mk and set GAME_DIR, or run: make GAME_DIR="X:/path/to/PlateUp")
endif
	@$(PS) "if (-not (Test-Path '$(GAME_DIR)/PlateUp_Data/Managed/KitchenMode.dll')) { Write-Error 'PlateUp assemblies not found in $(GAME_DIR). GAME_DIR must be the folder containing PlateUp.exe.'; exit 1 }"

compile: check-gamedir
	"$(DOTNET)" build "$(PROJECT)" -c $(CONFIG) -p:Deploy=false -p:GameDir="$(GAME_DIR)" -nologo -v:minimal

check-refs: compile
	"$(DOTNET)" run --project ../tools/refcheck -- "$(GAME_DIR)/PlateUp_Data/Managed" "$(DLL)"

deploy: check-refs
	@$(PS) "if (Get-Process PlateUp -ErrorAction SilentlyContinue) { Write-Error 'PlateUp is running - close the game first (mods load at startup).'; exit 1 }"
	@$(PS) "New-Item -ItemType Directory -Force -Path '$(MOD_DIR)' | Out-Null; Copy-Item -Force '$(DLL)' '$(MOD_DIR)'; Write-Host 'Deployed to $(MOD_DIR)'"

build: check-refs
	@$(PS) "Remove-Item -Recurse -Force '$(STAGE_DIR)' -ErrorAction SilentlyContinue; New-Item -ItemType Directory -Force -Path '$(STAGE_DIR)/Mods/PlateUpModLoader' | Out-Null; Copy-Item '$(DLL)' '$(STAGE_DIR)/Mods/PlateUpModLoader'; Copy-Item 'README.md','CHANGELOG.md' '$(STAGE_DIR)/Mods/PlateUpModLoader'; Compress-Archive -Force -Path '$(STAGE_DIR)/*' -DestinationPath '$(ZIP)'; Remove-Item -Recurse -Force '$(STAGE_DIR)'; Write-Host 'Created $(ZIP)'"

clean:
	@$(PS) "Remove-Item -Recurse -Force 'PlateUpModLoader/bin','PlateUpModLoader/obj','PlateUpModLoader.Tests/bin','PlateUpModLoader.Tests/obj','$(DIST_DIR)' -ErrorAction SilentlyContinue"

test:
	"$(DOTNET)" test PlateUpModLoader.Tests -nologo -v:minimal
