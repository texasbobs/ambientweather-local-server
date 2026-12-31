# Development checks

Use .NET 10 and Python 3.10 or newer. From a clean checkout, restore, build and run the entire NUnit solution without filters:

```sh
dotnet restore src/AmbientWeatherLocalServer.sln --locked-mode -m:1
dotnet list src/AmbientWeatherLocalServer.sln package --vulnerable --include-transitive --no-restore
dotnet build src/AmbientWeatherLocalServer.sln --no-restore --configuration Release -m:1
dotnet test src/AmbientWeatherLocalServer.sln --no-build --no-restore --configuration Release -m:1
python3 -B tools/test_privacy_check.py
python3 -B tools/privacy_check.py
```

The solution includes all four projects. Check all documentation settings: both disabled (UI and document return 404), document enabled/UI disabled (document 200, UI 404), both enabled (document and UI 200), and invalid UI enabled/document disabled (sanitized startup failure). Confirm the upload remains documented and optional REST operations appear only when REST is enabled. Verify GET and preflight requests carry no unintended CORS headers on ingestion, metrics, REST, Alpaca and documentation. CORS is not authentication. Enabled services still require administrator-managed trusted-network deployment.

In the WSL development environment, keep .NET commands single-node with `-m:1`. Parallel MSBuild project traversal fails under the restricted local process/socket environment; `-m:1` restores and builds without changing the SDK installation. NuGet `NU1900` means package vulnerability data was unavailable, so dependency advisory verification is incomplete even when locked restore succeeds.

CI runs the build and test suite on Windows and Linux. The Linux ARM64 job restores in locked mode and publishes a self-contained application. Container CI builds and exercises AMD64 and ARM64 images without publishing, generates CycloneDX SBOMs and runs a full-severity Trivy vulnerability and secret scan. Review scan artifacts; do not suppress findings. These jobs do not replace physical hardware, firmware or deployment qualification.

Build the documentation locally with the committed Ruby dependency lockfile; no Jekyll container is needed:

```sh
cd docs
bundle install
JEKYLL_ENV=production bundle exec jekyll build --destination ../_site
```

`bundle install` resolves the exact dependency graph from `docs/Gemfile.lock`. The Pages workflow uses the same lockfile.

Formal regression evidence must use a clean isolated checkout of the exact intended commit. Verify the source manifest before and after tests. Do not filter failures or call a partial run the full suite. See [AGENTS.md](https://github.com/philosowaffle/ambientweather-local-server/blob/main/AGENTS.md) for the project regression standard.

The staged privacy scan checks the complete Git index, including partially staged versions:

```sh
python3 -B tools/privacy_check.py --staged
```

See [CONTRIBUTING.md](https://github.com/philosowaffle/ambientweather-local-server/blob/main/CONTRIBUTING.md) for local hook instructions and [RELEASE_REVIEW.md](RELEASE_REVIEW.md) for broader release review requirements.
