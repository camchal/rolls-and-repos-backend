# syntax=docker/dockerfile:1

# ---- build ----------------------------------------------------------------
# Runs natively on the builder's architecture (fast), then cross-publishes to
# the target architecture ($TARGETARCH is amd64 or arm64, set by `docker build`).
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:11.0@sha256:d50f6bd1a60bcc7a16eb0ea542e5663a7ddba5308a35f106c53e5c4465873831 AS build
ARG TARGETARCH
WORKDIR /source

# Restore first, in its own layer, so NuGet is cached until a project file or the
# shared build props actually changes. -p:PublishReadyToRun pulls crossgen2 now so
# the publish below can run --no-restore.
COPY Directory.Build.props ./
COPY src/Api/Api.csproj                       src/Api/
COPY src/Application/Application.csproj        src/Application/
COPY src/Domain/Domain.csproj                 src/Domain/
COPY src/Infrastructure/Infrastructure.csproj src/Infrastructure/
RUN dotnet restore src/Api/Api.csproj -a "$TARGETARCH" -p:PublishReadyToRun=true

# Then the sources. Framework-dependent (the runtime lives in the base image) +
# ReadyToRun: IL is precompiled to native, so cold starts skip most JIT warmup.
# No trimming / no AOT, so nothing here fights TreatWarningsAsErrors.
COPY src/ src/
RUN dotnet publish src/Api/Api.csproj \
      -c Release \
      -a "$TARGETARCH" \
      --no-restore \
      -p:PublishReadyToRun=true \
      -o /app/publish

# ---- runtime --------------------------------------------------------------
# Chiseled: no shell, no package manager, non-root by default -> small + hardened.
# The "-extra" variant bundles ICU + tzdata (the app does date-window math for the
# GitHub contribution range, so keep real globalization data rather than invariant).
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled-extra@sha256:f9bd6be9b5ab75b8196bff0f0972580edaea7fa8ca04e6ef530950e33caee5b0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .

# Cloud Run routes traffic to $PORT (8080 by default); Kestrel listens there.
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080

# Non-root by default in the chiseled base; declared explicitly so the guarantee
# is pinned here (and satisfies static Dockerfile scanners). $APP_UID = 1654 "app".
USER $APP_UID

# SEC-002: the GitHub PAT is injected at runtime (Cloud Run secret / `docker run -e
# GitHub__Token=...`), never baked into the image.
ENTRYPOINT ["dotnet", "Api.dll"]
