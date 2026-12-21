# The development shell of the repository: the .NET SDK that global.json asks for, without a global install.
# Enter it with `devenv shell`, or run one command in it with `devenv shell -- dotnet build`.
{ pkgs, ... }:

{
  languages.dotnet = {
    enable = true;
    package = pkgs.dotnetCorePackages.sdk_10_0;
  };

  env.DOTNET_CLI_TELEMETRY_OPTOUT = "1";
  env.DOTNET_NOLOGO = "1";
}
