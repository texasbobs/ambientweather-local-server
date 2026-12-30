# Development checks

Use .NET 10 and Python 3.10 or newer. From a clean checkout, restore, build and run the entire NUnit solution without filters:

```sh
dotnet restore src/AmbientWeatherLocalServer.sln
dotnet build src/AmbientWeatherLocalServer.sln --no-restore --configuration Release
dotnet test src/AmbientWeatherLocalServer.sln --no-build --no-restore --configuration Release
python3 -B tools/test_privacy_check.py
python3 -B tools/privacy_check.py
```

CI runs the build and test suite on Windows and Linux. The Linux ARM64 job publishes a self-contained application. Docker CI builds AMD64 and ARM64 images without publishing. These jobs do not replace physical hardware, firmware or deployment qualification.

Formal regression evidence must use a clean isolated checkout of the exact intended commit. Verify the source manifest before and after tests. Do not filter failures or call a partial run the full suite. See [AGENTS.md](https://github.com/philosowaffle/ambientweather-local-server/blob/main/AGENTS.md) for the project regression standard.

The staged privacy scan checks the complete Git index, including partially staged versions:

```sh
python3 -B tools/privacy_check.py --staged
```

See [CONTRIBUTING.md](https://github.com/philosowaffle/ambientweather-local-server/blob/main/CONTRIBUTING.md) for local hook instructions and [RELEASE_REVIEW.md](RELEASE_REVIEW.md) for broader release review requirements.
