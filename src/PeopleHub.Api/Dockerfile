# Build context must be the repository root:
#   docker build -f src/PeopleHub.Api/Dockerfile .
# Stage 1: keep only *.csproj files so the restore layer is cached and any new
# project under src/ (e.g. PeopleHub.Data.Migrations.*) is picked up automatically.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS csproj-only
WORKDIR /src
COPY src/ src/
RUN find src -type f ! -name '*.csproj' -delete && find src -type d -empty -delete

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY --from=csproj-only /src/src/ src/
RUN dotnet restore src/PeopleHub.Api/PeopleHub.Api.csproj
COPY src/ src/
RUN dotnet publish src/PeopleHub.Api/PeopleHub.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "PeopleHub.Api.dll"]
