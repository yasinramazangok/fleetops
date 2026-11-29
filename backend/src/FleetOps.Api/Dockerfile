# Build context: backend/ (see docker-compose.yml).
# global.json is deliberately not copied: it pins an SDK feature band that can be newer than the
# one in the image; the image tag already pins the .NET 10 SDK.

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first so the package layer is cached until a project file changes.
COPY Directory.Build.props ./
COPY src/FleetOps.Api/FleetOps.Api.csproj src/FleetOps.Api/
RUN dotnet restore src/FleetOps.Api/FleetOps.Api.csproj

COPY src/FleetOps.Api/ src/FleetOps.Api/
RUN dotnet publish src/FleetOps.Api/FleetOps.Api.csproj --configuration Release --no-restore --output /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app ./

ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080

# Built-in non-root user of the .NET images.
USER $APP_UID
ENTRYPOINT ["dotnet", "FleetOps.Api.dll"]
