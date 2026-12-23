# Builds dnSpy on Linux/macOS. Use build.ps1 on Windows. Run 'make help' to list the targets.
#
# Only wraps the dotnet commands, MSBuild does the incremental builds so every target is phony.
# Keep it compatible with GNU Make 3.81, it's the version that macOS has.

CONFIGURATION := Release
TFM := net10.0
SDK_MAJOR := 10
# Runtime identifiers to publish, separated by spaces. The default is the current OS/arch.
RID ?=
# Extra arguments passed to the test programs
ARGS ?=
# MSBuild reads environment variables as properties
unexport RID ARGS CONFIGURATION TFM SDK_MAJOR PREFIX DESTDIR

# Where 'make install' puts the files. DESTDIR is prepended to it, it's for building packages.
PREFIX ?= /usr/local
DESTDIR ?=
# The shell doesn't expand the ~ in 'make PREFIX=~/.local'
override PREFIX := $(patsubst ~/%,$(HOME)/%,$(PREFIX))
INSTALL_DIR = $(DESTDIR)$(PREFIX)/lib/dnSpy
INSTALL_BIN = $(DESTDIR)$(PREFIX)/bin
# Lists the installed files
INSTALL_MANIFEST = $(INSTALL_DIR)/install-manifest.txt

CONSOLE_PROJECT := dnSpy/dnSpy.Console/dnSpy.Console.csproj
AVALONIA_PROJECT := dnSpy/dnSpy.Avalonia/dnSpy.Avalonia.csproj
AVALONIA_TEST_DIR := dnSpy/dnSpy.Avalonia.SmokeTest
AVALONIA_EXAMPLE_EXTENSION_PROJECT := Extensions/Examples/Example3.Avalonia.Extension/Example3.Avalonia.Extension.csproj
DEBUGGER_TEST_DIR := Extensions/dnSpy.Debugger/dnSpy.Debugger.DotNet.CorDebug.SmokeTest
OUTPUT := dnSpy/dnSpy/bin/$(CONFIGURATION)/$(TFM)

# The first 'dotnet' that has the required SDK, unless DOTNET is set
ifeq ($(strip $(DOTNET)),)
DOTNET := $(shell for d in dotnet "$$HOME/.dotnet/dotnet"; do \
	if "$$d" --list-sdks 2>/dev/null | grep -q '^$(SDK_MAJOR)\.'; then echo "$$d"; break; fi; done)
else
# The shell doesn't expand the ~ in 'make DOTNET=~/.dotnet/dotnet'
override DOTNET := $(patsubst ~/%,$(HOME)/%,$(DOTNET))
endif

# The test programs and the built executables need the runtime that belongs to that SDK
ifeq ($(strip $(DOTNET_ROOT)),)
DOTNET_ROOT := $(shell d=$$(command -v "$(DOTNET)") && dirname "$$(readlink -f "$$d")")
DEFAULT_DOTNET_ROOT := $(shell d=$$(command -v dotnet) && dirname "$$(readlink -f "$$d")")
ifneq ($(DOTNET_ROOT),$(DEFAULT_DOTNET_ROOT))
DOTNET_ROOT_HINT := $(DOTNET_ROOT)
endif
endif
export DOTNET_ROOT

BUILD = "$(DOTNET)" build -v:m -c $(CONFIGURATION)
BUILD_NET = $(BUILD) -f $(TFM)

# $(call runtime-hint,publish target)
define runtime-hint
@if [ -n "$(DOTNET_ROOT_HINT)" ]; then \
	echo "The .NET $(SDK_MAJOR) runtime isn't your default 'dotnet'. Run it with DOTNET_ROOT=$(DOTNET_ROOT_HINT) or use 'make $(1)' to get a self-contained build."; \
fi
endef

# Sets the shell variable rids to RID or the current OS/arch
define get-rids
rids="$(RID)"; \
if [ -z "$$rids" ]; then \
	case "$$(uname -s)" in \
	Linux) os=linux; if ldd --version 2>&1 | grep -qi musl; then os=linux-musl; fi ;; \
	Darwin) os=osx ;; \
	*) echo "Unknown OS '$$(uname -s)', set RID to a runtime identifier" >&2; exit 1 ;; \
	esac; \
	case "$$(uname -m)" in \
	x86_64 | amd64) arch=x64 ;; \
	aarch64 | arm64) arch=arm64 ;; \
	armv7l) arch=arm ;; \
	*) echo "Unknown architecture '$$(uname -m)', set RID to a runtime identifier" >&2; exit 1 ;; \
	esac; \
	rids="$$os-$$arch"; \
fi
endef

# $(call publish,project,executable name)
define publish
@set -e; \
$(get-rids); \
for rid in $$rids; do \
	case "$$rid" in osx-*) \
		if [ "$$(uname -s)" != Darwin ]; then \
			echo "Warning: $$rid isn't being published on macOS so $(2) won't be signed. macOS on Apple silicon refuses to run unsigned executables." >&2; \
		fi ;; \
	esac; \
	"$(DOTNET)" publish -v:m -c $(CONFIGURATION) -f $(TFM) -r "$$rid" --self-contained $(1); \
	echo "Published $(OUTPUT)/$$rid/publish"; \
done
endef

# Only removes the files that were installed, users can add extensions to the app dir
define remove-installed
if [ -f "$(INSTALL_MANIFEST)" ]; then \
	while IFS= read -r f; do rm -f "$(INSTALL_DIR)/$$f"; done < "$(INSTALL_MANIFEST)"; \
	rm -f "$(INSTALL_MANIFEST)"; \
	for exe in dnSpy.Console dnSpy.Avalonia; do \
		if [ "$$(readlink "$(INSTALL_BIN)/$$exe")" = "../lib/dnSpy/$$exe" ]; then rm -f "$(INSTALL_BIN)/$$exe"; fi; \
	done; \
	find "$(INSTALL_DIR)" -depth -type d -exec rmdir {} \; 2>/dev/null || true; \
fi
endef

.DEFAULT_GOAL := console
.PHONY: console publish avalonia avalonia-publish avalonia-test debugger-test all install uninstall clean help check-sdk
# The projects share dependencies and output dirs so 'make -j' can't build them at the same time
.NOTPARALLEL:

console: check-sdk
	$(BUILD_NET) $(CONSOLE_PROJECT)
	@echo "Built $(OUTPUT)/dnSpy.Console"
	$(call runtime-hint,publish)

publish: check-sdk
	$(call publish,$(CONSOLE_PROJECT),dnSpy.Console)

avalonia: check-sdk
	$(BUILD_NET) $(AVALONIA_PROJECT)
	$(BUILD_NET) $(AVALONIA_EXAMPLE_EXTENSION_PROJECT)
	@echo "Built $(OUTPUT)/dnSpy.Avalonia"
	$(call runtime-hint,avalonia-publish)

avalonia-publish: check-sdk
	$(call publish,$(AVALONIA_PROJECT),dnSpy.Avalonia)

avalonia-test: check-sdk
	$(BUILD_NET) $(AVALONIA_TEST_DIR)/dnSpy.Avalonia.SmokeTest.csproj
	$(AVALONIA_TEST_DIR)/bin/$(CONFIGURATION)/$(TFM)/dnSpy.Avalonia.SmokeTest $(ARGS)

debugger-test: check-sdk
	$(BUILD_NET) $(DEBUGGER_TEST_DIR)/dnSpy.Debugger.DotNet.CorDebug.SmokeTest.csproj
	$(DEBUGGER_TEST_DIR)/bin/$(CONFIGURATION)/$(TFM)/dnSpy.Debugger.DotNet.CorDebug.SmokeTest $(ARGS)

# dnSpy.slnx doesn't build the net10.0-only projects
all: check-sdk
	$(BUILD) dnSpy.slnx
	$(BUILD_NET) $(DEBUGGER_TEST_DIR)/dnSpy.Debugger.DotNet.CorDebug.SmokeTest.csproj
	$(BUILD_NET) $(AVALONIA_PROJECT)
	$(BUILD_NET) $(AVALONIA_EXAMPLE_EXTENSION_PROJECT)

# Doesn't build anything so 'sudo make install' doesn't create files owned by root in the repo
install:
	@set -e; umask 022; \
	$(get-rids); \
	src="$(OUTPUT)/$$rids/publish"; \
	if [ ! -x "$$src/dnSpy.Console" ] && [ ! -x "$$src/dnSpy.Avalonia" ]; then \
		echo "Nothing to install in $$src. Run 'make publish avalonia-publish' first (without sudo)." >&2; \
		exit 1; \
	fi; \
	$(remove-installed); \
	mkdir -p "$(INSTALL_DIR)" "$(INSTALL_BIN)"; \
	(cd "$$src" && find . -type f) > "$(INSTALL_MANIFEST)"; \
	cp -R "$$src/." "$(INSTALL_DIR)"; \
	(cd "$(INSTALL_DIR)" && tr '\n' '\0' < install-manifest.txt | xargs -0 chmod u=rwX,go=rX); \
	for exe in dnSpy.Console dnSpy.Avalonia; do \
		if [ -x "$$src/$$exe" ]; then \
			ln -sf "../lib/dnSpy/$$exe" "$(INSTALL_BIN)/$$exe"; \
			echo "Installed $(INSTALL_BIN)/$$exe"; \
		fi; \
	done

uninstall:
	@set -e; \
	if [ ! -f "$(INSTALL_MANIFEST)" ]; then echo "dnSpy isn't installed in $(DESTDIR)$(PREFIX)" >&2; exit 1; fi; \
	$(remove-installed); \
	if [ -d "$(INSTALL_DIR)" ]; then echo "Kept the files in $(INSTALL_DIR) that weren't installed by 'make install'"; fi; \
	echo "Uninstalled dnSpy from $(DESTDIR)$(PREFIX)"

# Only removes the ignored bin and obj dirs, IDE settings and new source files are kept. The dirs are passed to
# git clean one by one since it also removes other ignored dirs (eg. .idea) if it gets a wildcard.
clean:
	@set -e; \
	for d in . $$(git submodule foreach --quiet --recursive 'echo "$$displaypath"'); do \
		git -C "$$d" ls-files -o -i --exclude-standard --directory | { grep -E '(^|/)(bin|obj)/$$' || true; } | \
		while IFS= read -r p; do git -C "$$d" clean -fdXq -- "$$p"; done; \
	done
	@echo "Removed the bin and obj dirs"

check-sdk:
	@if ! "$(DOTNET)" --list-sdks 2>/dev/null | grep -q '^$(SDK_MAJOR)\.'; then \
		echo "A .NET $(SDK_MAJOR) SDK is required. Install it or set DOTNET to its 'dotnet' executable." >&2; \
		exit 1; \
	fi

help:
	@echo "make [console]         Build dnSpy.Console, needs a .NET $(SDK_MAJOR) runtime to run (default)"
	@echo "make publish           Publish a self-contained dnSpy.Console, doesn't need .NET installed"
	@echo "make avalonia          Build dnSpy.Avalonia (preview) and the example extension"
	@echo "make avalonia-publish  Publish a self-contained dnSpy.Avalonia"
	@echo "make avalonia-test     Build and run the dnSpy.Avalonia smoke test, no display is needed"
	@echo "make debugger-test     Build and run the cross-platform debugger engine test"
	@echo "make all               Build the whole solution and dnSpy.Avalonia. The WPF GUI is compiled"
	@echo "                       but only runs on Windows"
	@echo "make install           Install the published dnSpy.Console and/or dnSpy.Avalonia to PREFIX"
	@echo "make uninstall         Remove the installed files from PREFIX"
	@echo "make clean             Remove all build output, also in the submodules"
	@echo
	@echo "The output is in $(OUTPUT), or <rid>/publish in that dir when publishing."
	@echo
	@echo "Variables:"
	@echo "  RID=\"linux-x64 osx-arm64\"     Runtime identifiers to publish, defaults to the current OS/arch."
	@echo "                                osx-* must be published on macOS so the executable gets signed"
	@echo "  ARGS=\"--screenshots dir\"      Arguments passed to the test programs"
	@echo "  PREFIX=~/.local               Where to install, defaults to /usr/local (needs sudo)"
	@echo "  DOTNET=~/.dotnet/dotnet       The dotnet executable of a .NET $(SDK_MAJOR) SDK"
