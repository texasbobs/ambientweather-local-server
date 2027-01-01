###################
# PINNED .NET 10 SDK BUILD ENVIRONMENT
###################
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0.405-noble@sha256:20ea3ff66cb468380b277c332b64cf816a385e44179a11f43fbd9385de4b0f60 AS sdk

# Keep the two fixed Noble security updates explicit and version-pinned. The
# SDK image digest pins the starting package set; exact versions make this
# servicing delta reviewable and fail closed if Ubuntu no longer serves them.
RUN apt-get update \
	&& apt-get install --yes --no-install-recommends \
		curl=8.5.0-2ubuntu10.18 \
		libcurl3t64-gnutls=8.5.0-2ubuntu10.18 \
		libcurl4t64=8.5.0-2ubuntu10.18 \
		libexpat1=2.6.1-2ubuntu0.10 \
	&& rm -rf /var/lib/apt/lists/*

###################
# BUILD LAYER
###################
FROM sdk AS build

WORKDIR /build
COPY global.json ./global.json
RUN sdk_version="$(dotnet --version)" \
	&& printf 'Resolved .NET SDK: %s\n' "$sdk_version" \
	&& test "$sdk_version" = "10.0.405"
RUN mkdir -p /build/runtime/data /build/runtime/output \
	&& chmod 0770 /build/runtime/data /build/runtime/output
COPY src/ ./src/
ARG TARGETARCH
ARG ALS_VERSION

RUN dotnet restore src/Api/Api.csproj --locked-mode
RUN dotnet publish src/Api/Api.csproj -c Release --arch "$TARGETARCH" --no-restore \
	--no-self-contained -o /build/published/api \
	-p:ALS_VERSION="$ALS_VERSION" \
	-p:DebugType=None -p:DebugSymbols=false

###################
# MINIMAL RUNTIME
###################
FROM mcr.microsoft.com/dotnet/aspnet:10.0.16-noble-chiseled@sha256:b0d2fb5222beaf8dd6501192a8cafbef42a04fcfcc72602ecd4c4e756aacc2fb AS final

WORKDIR /app
COPY LICENSE ./LICENSE
COPY --from=build /build/published/api ./api
COPY api.configuration.example.json ./configuration.local.json
COPY --from=build --chown=1017:1017 /build/runtime/data/ ./data/
COPY --from=build --chown=1017:1017 /build/runtime/output/ ./output/

EXPOSE 8080 8443
USER 1017:1017
ENTRYPOINT ["/app/api/Api"]
