###################
# CREATE FINAL LAYER
###################
FROM mcr.microsoft.com/dotnet/aspnet:10.0.16-noble@sha256:482bca7e7729e4a3231f67968b91a9ae167943e8d9f1c9b3e8f4ec0216c3afeb AS final

WORKDIR /app

RUN mkdir -p /app/data /app/output \
	&& chown 1017:1017 /app/data /app/output \
	&& chmod 0770 /app/data /app/output

###################
# BUILD LAYER
###################
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0.405-noble@sha256:20ea3ff66cb468380b277c332b64cf816a385e44179a11f43fbd9385de4b0f60 AS build

WORKDIR /build
COPY src/ ./src/
ARG TARGETARCH
ARG VERSION

RUN dotnet restore src/Api/Api.csproj --locked-mode
RUN dotnet publish src/Api/Api.csproj -c Release --arch "$TARGETARCH" --no-restore \
	--no-self-contained -o /build/published/api -p:VersionSuffix="$VERSION" \
	-p:DebugType=None -p:DebugSymbols=false

###################
# FINAL
###################
FROM final

COPY LICENSE ./LICENSE

COPY --from=build /build/published/api ./api

COPY api.configuration.example.json ./configuration.local.json

COPY --chmod=0555 ./docker/entrypoint.sh .

EXPOSE 8080 8443
USER 1017:1017
ENTRYPOINT ["/app/entrypoint.sh"]
CMD ["api"]
