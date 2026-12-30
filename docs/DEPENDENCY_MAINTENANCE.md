# Dependency maintenance

Dependabot checks NuGet, Docker base images, Bundler and GitHub Actions weekly and opens bounded pull requests. Each update needs human review before merge.

The CI restore uses .NET NuGet auditing and reports known package advisories. Treat those warnings as review findings; they do not currently fail the build. GitHub dependency graph, Dependabot alerts and security update settings require manual maintainer enablement where available. Static analysis remains a separate roadmap item.

For each proposal, check the upstream release notes, security advisories, supported .NET target, Windows/Linux/ARM64/Docker effects, transitive changes, license compatibility and lockfiles. Run the complete unfiltered regression suite and privacy checks. Review runtime and package contents when relevant. Separate security urgency from authorization to publish.

Do not merge an update solely because Dependabot or CI is green. Do not put credentials in package feeds, workflow logs or build arguments. Maintainers should review Dependabot alerts and GitHub security advisories regularly. Enable repository security features manually where available.
