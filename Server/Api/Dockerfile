# Build context: the repository root (docker build -f Server/Api/Dockerfile .): Directory.Build.props and
# nuget.config live there.
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:80
EXPOSE 80

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["nuget.config", "./"]
COPY ["Directory.Build.props", "./"]
COPY ["Server/Api/Api.csproj", "Server/Api/"]
COPY ["Server/Domain/Domain.csproj", "Server/Domain/"]
COPY ["Server/Infrastructure/Infrastructure.csproj", "Server/Infrastructure/"]

# The gaeco packages (Gaeco.*) come from the gaeco feed: mount a NuGet config with it as build
# secret "nugetconfig" (as the pipelines of the other gaeco apps do). Without it the repository's nuget.config applies.
RUN --mount=type=secret,id=nugetconfig \
    if [ -f /run/secrets/nugetconfig ]; then \
      dotnet restore "Server/Api/Api.csproj" --configfile /run/secrets/nugetconfig; \
    else \
      dotnet restore "Server/Api/Api.csproj"; \
    fi

COPY Server/ Server/

WORKDIR "/src/Server/Api"
RUN dotnet publish "Api.csproj" -c Release -o /app/publish --no-restore

FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "Gaeco.Aasx.Api.dll"]
