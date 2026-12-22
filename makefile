.PHONY: help clean build-desktop build-cli build-browser build publish-desktop publish-cli publish-browser run-browser publish hooks workloads format format-check lint lint-api test icons app-macos install-macos
.DEFAULT_GOAL := help

ARCH := x64
OS := win
CONFIGURATION := Release
DOTNET := net10.0

# The macOS bundle is for the architecture of this Mac, unless ARCH is on the command line.
MAC_ARCH := $(if $(filter command line,$(origin ARCH)),$(ARCH),$(if $(filter arm64,$(shell uname -m)),arm64,x64))
MAC_INSTALL_DIR := /Applications
MAC_APP := src/Zametek.ProjectPlan.Desktop/bin/$(CONFIGURATION)/$(DOTNET)/osx-$(MAC_ARCH)/projectplan.net.app

help:
	@echo "ARCH=x64|x86|arm64"
	@echo "OS=win|linux|osx"
	@grep -E '^[a-zA-Z_-]+:.*?## .*$$' $(MAKEFILE_LIST) | sort | awk 'BEGIN {FS = ":.*?## "}; {printf "\033[36m%-30s\033[0m %s\n", $$1, $$2}'



clean: ## Clean the solution
	dotnet clean -c $(CONFIGURATION)



build-desktop: ## Compile projectplan.net
	dotnet build -c $(CONFIGURATION) --os $(OS) --arch $(ARCH) --self-contained=true src/Zametek.ProjectPlan.Desktop/Zametek.ProjectPlan.Desktop.csproj

build-cli: ## Compile projectplan.net cli
	dotnet build -c $(CONFIGURATION) --os $(OS) --arch $(ARCH) --self-contained=true src/Zametek.ProjectPlan.CommandLine/Zametek.ProjectPlan.CommandLine.csproj

build-browser: ## Compile the web app (requires the wasm-tools workload - see the workloads target)
	dotnet build -c $(CONFIGURATION) src/Zametek.ProjectPlan.Browser/Zametek.ProjectPlan.Browser.csproj

build: build-desktop build-cli build-browser ## Compile all projects



publish-desktop: build-desktop ## Publish projectplan.net
	dotnet publish -p:publishsinglefile=true --self-contained=true -c $(CONFIGURATION) --os $(OS) --arch $(ARCH) src/Zametek.ProjectPlan.Desktop/Zametek.ProjectPlan.Desktop.csproj --output src/Zametek.ProjectPlan.Desktop/bin/$(CONFIGURATION)/$(DOTNET)/$(OS)-$(ARCH)/publish/

publish-cli: build-cli ## Publish projectplan.net cli
	dotnet publish -p:publishsinglefile=true --self-contained=true -c $(CONFIGURATION) --os $(OS) --arch $(ARCH) src/Zametek.ProjectPlan.CommandLine/Zametek.ProjectPlan.CommandLine.csproj --output src/Zametek.ProjectPlan.CommandLine/bin/$(CONFIGURATION)/$(DOTNET)/$(OS)-$(ARCH)/publish/

publish-browser: build-browser ## Publish the web app as a static site (AppBundle)
	dotnet publish -c $(CONFIGURATION) src/Zametek.ProjectPlan.Browser/Zametek.ProjectPlan.Browser.csproj

run-browser: ## Serve the web app locally on http://localhost:5210
	dotnet run --project src/Zametek.ProjectPlan.Browser/Zametek.ProjectPlan.Browser.csproj

publish: publish-desktop publish-cli ## Publish all projects


hooks: ## Install pre-commit hooks (run once after cloning)
	dotnet tool restore
	dotnet husky install

workloads: ## Install the WebAssembly build toolchain for the browser head (run once after cloning)
	dotnet workload install wasm-tools

format: ## Apply code formatting (style rules only)
	dotnet format style Zametek.ProjectPlan.slnf

format-check: ## Check code style without modifying files
	dotnet format style --verify-no-changes Zametek.ProjectPlan.slnf

lint: ## Build the solution (NU1903 warnings logged but not errors)
	dotnet build --configuration Release Zametek.ProjectPlan.slnf

lint-api: ## Lint the API description (docs/openapi.yaml) with Spectral, as CI does - needs Node.js
	npx --yes @stoplight/spectral-cli@6.15.0 lint docs/openapi.yaml --ruleset .spectral.yaml --fail-severity warn

test: ## Run all tests
	dotnet test --configuration Release Zametek.ProjectPlan.slnf

icons: ## Make the icon files from pkg/icon/zpp.svg - needs ImageMagick with librsvg
	mkdir -p obj/icon
	magick -background none pkg/icon/zpp.svg -crop 848x848+88+88 +repage -resize 256x256 PNG32:obj/icon/256.png
	for size in 128 64 48 32 24 16; do magick obj/icon/256.png -resize $${size}x$${size} PNG32:obj/icon/$${size}.png; done
	ruby pkg/icon/make-ico.rb src/Zametek.ProjectPlan.Desktop/Assets/zpp.ico obj/icon/256.png obj/icon/128.png obj/icon/64.png obj/icon/48.png obj/icon/32.png obj/icon/24.png obj/icon/16.png
	cp src/Zametek.ProjectPlan.Desktop/Assets/zpp.ico src/Zametek.Resource.ProjectPlan/Icons/zpp.ico
	cp src/Zametek.ProjectPlan.Desktop/Assets/zpp.ico pkg/Zametek.ProjectPlan.MsiPackager/zpp.ico
	magick -background none pkg/icon/zpp.svg -resize 512x512 src/Zametek.ProjectPlan.Desktop/Assets/zpp.png

app-macos: ## Make projectplan.net.app for macOS - needs macOS (iconutil, codesign) and ImageMagick with librsvg
	dotnet publish --self-contained=true -c $(CONFIGURATION) --os osx --arch $(MAC_ARCH) src/Zametek.ProjectPlan.Desktop/Zametek.ProjectPlan.Desktop.csproj --output obj/macos/publish-$(MAC_ARCH)/
	rm -rf "$(MAC_APP)" obj/macos/zpp.iconset
	mkdir -p "$(MAC_APP)/Contents/MacOS" "$(MAC_APP)/Contents/Resources" obj/macos/zpp.iconset
	cp -R obj/macos/publish-$(MAC_ARCH)/. "$(MAC_APP)/Contents/MacOS/"
	sed "s/@VERSION@/$$(dotnet msbuild src/Zametek.ProjectPlan.Desktop/Zametek.ProjectPlan.Desktop.csproj -getProperty:VersionPrefix)/" pkg/macos/Info.plist > "$(MAC_APP)/Contents/Info.plist"
	for size in 16 32 128 256 512; do \
		magick -background none pkg/icon/zpp.svg -resize $${size}x$${size} PNG32:obj/macos/zpp.iconset/icon_$${size}x$${size}.png; \
		magick -background none pkg/icon/zpp.svg -resize $$(($${size} * 2))x$$(($${size} * 2)) PNG32:obj/macos/zpp.iconset/icon_$${size}x$${size}@2x.png; \
	done
	iconutil -c icns -o "$(MAC_APP)/Contents/Resources/zpp.icns" obj/macos/zpp.iconset
	codesign --force --deep --sign - "$(MAC_APP)"
	@echo "$(MAC_APP)"

install-macos: app-macos ## Copy projectplan.net.app to /Applications (MAC_INSTALL_DIR), where Finder, Spotlight, Alfred and Launchpad find it
	rm -rf "$(MAC_INSTALL_DIR)/projectplan.net.app"
	mkdir -p "$(MAC_INSTALL_DIR)"
	cp -R "$(MAC_APP)" "$(MAC_INSTALL_DIR)/"
	@echo "$(MAC_INSTALL_DIR)/projectplan.net.app"
