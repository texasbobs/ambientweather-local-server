###################
# CREATE FINAL LAYER
###################
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final

RUN apt-get update \
	&& apt-get install -y --no-install-recommends bash tzdata util-linux \
	&& rm -rf /var/lib/apt/lists/*

RUN groupadd -g 1017 awuser && useradd -g awuser -u 1017 awuser

WORKDIR /app

COPY --from=pyroscope/pyroscope:latest /usr/bin/pyroscope /usr/bin/pyroscope
ENV PYROSCOPE_APPLICATION_NAME=ambientweather.api

RUN mkdir -m770 {data}

###################
# BUILD LAYER
###################
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0 AS build

WORKDIR /build
COPY src/ ./src/
ARG TARGETARCH
ARG VERSION

RUN dotnet publish src/Api/Api.csproj -c Release -a "$TARGETARCH" \
	--no-self-contained -o /build/published/api -p:VersionSuffix="$VERSION"

###################
# FINAL
###################
FROM final

COPY LICENSE ./LICENSE

COPY --from=build /build/published/api ./api

COPY api.configuration.example.json ./api/configuration.local.json

COPY --chmod=770 ./docker/entrypoint.sh .

EXPOSE 8080 8443
ENTRYPOINT ["/app/entrypoint.sh"]
CMD ["api"]
