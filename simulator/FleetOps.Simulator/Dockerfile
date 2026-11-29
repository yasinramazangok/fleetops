# Build context: simulator/ (see docker-compose.yml).
# global.json is deliberately not copied: it pins an SDK feature band that can be newer than the
# one in the image; the image tag already pins the .NET 10 SDK.

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first so the package layer is cached until a project file changes.
COPY Directory.Build.props ./
COPY FleetOps.Simulator/FleetOps.Simulator.csproj FleetOps.Simulator/
RUN dotnet restore FleetOps.Simulator/FleetOps.Simulator.csproj

COPY FleetOps.Simulator/ FleetOps.Simulator/
RUN dotnet publish FleetOps.Simulator/FleetOps.Simulator.csproj --configuration Release --no-restore --output /app

FROM mcr.microsoft.com/dotnet/runtime:10.0 AS final
WORKDIR /app
COPY --from=build /app ./

# Built-in non-root user of the .NET images.
USER $APP_UID
ENTRYPOINT ["dotnet", "FleetOps.Simulator.dll"]
