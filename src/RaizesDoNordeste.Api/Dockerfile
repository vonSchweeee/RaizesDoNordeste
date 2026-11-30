FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/RaizesDoNordeste.Domain/RaizesDoNordeste.Domain.csproj src/RaizesDoNordeste.Domain/
COPY src/RaizesDoNordeste.Application/RaizesDoNordeste.Application.csproj src/RaizesDoNordeste.Application/
COPY src/RaizesDoNordeste.Infrastructure/RaizesDoNordeste.Infrastructure.csproj src/RaizesDoNordeste.Infrastructure/
COPY src/RaizesDoNordeste.Api/RaizesDoNordeste.Api.csproj src/RaizesDoNordeste.Api/
RUN dotnet restore src/RaizesDoNordeste.Api/RaizesDoNordeste.Api.csproj
COPY src/ src/
RUN dotnet publish src/RaizesDoNordeste.Api/RaizesDoNordeste.Api.csproj --configuration Release --no-restore --output /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
RUN apt-get update \
    && apt-get install --yes --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app ./
ENV ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_gcServer=1
EXPOSE 8080
USER $APP_UID
HEALTHCHECK --interval=10s --timeout=3s --start-period=30s --retries=6 CMD ["curl", "--fail", "--silent", "--show-error", "http://localhost:8080/health/live"]
ENTRYPOINT ["dotnet", "RaizesDoNordeste.Api.dll"]
