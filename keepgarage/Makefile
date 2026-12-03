# PlateUp Keep Garage – build & deploy helper.
#
#   make                 same as `make build`
#   make build           build + zip ready for a release (dist\PlateUpKeepGarage-<version>.zip)
#   make test            run the unit tests (no game needed)
#   make deploy          build + copy to $(GAME_DIR)\Mods\PlateUpKeepGarage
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

PROJECT    := PlateUpKeepGarage/PlateUpKeepGarage.csproj
# Single source of truth for the version (csproj, Mod.Version and the zip name).
VERSION    := $(strip $(file < version.txt))
DLL        := PlateUpKeepGarage/bin/$(CONFIG)/netstandard2.1/PlateUpKeepGarage.dll
MOD_DIR    := $(GAME_DIR)/Mods/PlateUpKeepGarage
DIST_DIR   := dist
STAGE_DIR  := $(DIST_DIR)/stage
ZIP        := $(DIST_DIR)/PlateUpKeepGarage-$(VERSION).zip

PS := powershell -NoProfile -ExecutionPolicy Bypass -Command

.PHONY: all build compile deploy clean check-gamedir test

all: build

check-gamedir:
ifeq ($(strip $(GAME_DIR)),)
	$(error GAME_DIR is not set. Copy local.mk.example to local.mk and set GAME_DIR, or run: make GAME_DIR="X:/path/to/PlateUp")
endif
	@$(PS) "if (-not (Test-Path '$(GAME_DIR)/PlateUp_Data/Managed/KitchenMode.dll')) { Write-Error 'PlateUp assemblies not found in $(GAME_DIR). GAME_DIR must be the folder containing PlateUp.exe.'; exit 1 }"

compile: check-gamedir
	"$(DOTNET)" build "$(PROJECT)" -c $(CONFIG) -p:Deploy=false -p:GameDir="$(GAME_DIR)" -nologo -v:minimal

deploy: compile
	@$(PS) "if (Get-Process PlateUp -ErrorAction SilentlyContinue) { Write-Error 'PlateUp is running - close the game first (mods load at startup).'; exit 1 }"
	@$(PS) "New-Item -ItemType Directory -Force -Path '$(MOD_DIR)' | Out-Null; Copy-Item -Force '$(DLL)' '$(MOD_DIR)'; Write-Host 'Deployed to $(MOD_DIR)'"

build: compile
	@$(PS) "Remove-Item -Recurse -Force '$(STAGE_DIR)' -ErrorAction SilentlyContinue; New-Item -ItemType Directory -Force -Path '$(STAGE_DIR)/Mods/PlateUpKeepGarage' | Out-Null; Copy-Item '$(DLL)' '$(STAGE_DIR)/Mods/PlateUpKeepGarage'; Copy-Item 'README.md','CHANGELOG.md' '$(STAGE_DIR)/Mods/PlateUpKeepGarage'; Compress-Archive -Force -Path '$(STAGE_DIR)/*' -DestinationPath '$(ZIP)'; Remove-Item -Recurse -Force '$(STAGE_DIR)'; Write-Host 'Created $(ZIP)'"

clean:
	@$(PS) "Remove-Item -Recurse -Force 'PlateUpKeepGarage/bin','PlateUpKeepGarage/obj','PlateUpKeepGarage.Tests/bin','PlateUpKeepGarage.Tests/obj','$(DIST_DIR)' -ErrorAction SilentlyContinue"

test:
	"$(DOTNET)" test PlateUpKeepGarage.Tests -nologo -v:minimal
