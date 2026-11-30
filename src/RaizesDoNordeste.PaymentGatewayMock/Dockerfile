FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/RaizesDoNordeste.PaymentGatewayMock/RaizesDoNordeste.PaymentGatewayMock.csproj src/RaizesDoNordeste.PaymentGatewayMock/
RUN dotnet restore src/RaizesDoNordeste.PaymentGatewayMock/RaizesDoNordeste.PaymentGatewayMock.csproj
COPY src/RaizesDoNordeste.PaymentGatewayMock/ src/RaizesDoNordeste.PaymentGatewayMock/
RUN dotnet publish src/RaizesDoNordeste.PaymentGatewayMock/RaizesDoNordeste.PaymentGatewayMock.csproj --configuration Release --no-restore --output /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
RUN apt-get update \
    && apt-get install --yes --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app ./
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID
HEALTHCHECK --interval=10s --timeout=3s --start-period=15s --retries=6 CMD ["curl", "--fail", "--silent", "--show-error", "http://localhost:8080/health"]
ENTRYPOINT ["dotnet", "RaizesDoNordeste.PaymentGatewayMock.dll"]
