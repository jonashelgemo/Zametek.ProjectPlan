.PHONY: help clean build-desktop build-cli build-browser build publish-desktop publish-cli publish-browser run-browser publish hooks workloads format format-check lint lint-api test icons
.DEFAULT_GOAL := help

ARCH := x64
OS := win
CONFIGURATION := Release
DOTNET := net10.0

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
