FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY .config/ .config/
COPY Directory.Build.props ./
COPY src/Customers.Api/Customers.Api.csproj src/Customers.Api/
RUN dotnet restore src/Customers.Api/Customers.Api.csproj
COPY src/ src/
RUN dotnet publish src/Customers.Api/Customers.Api.csproj -c Release --no-restore -o /out/app /p:UseAppHost=false

# Migration bundle. The host is only built (never started) at design time, so the values below are
# build-time placeholders that exist only in this stage and are not secrets.
FROM build AS bundle
ENV ConnectionStrings__Customers=placeholder \
    RabbitMq__Host=placeholder RabbitMq__Username=placeholder RabbitMq__Password=placeholder
RUN dotnet tool restore \
 && dotnet ef migrations bundle --project src/Customers.Api/Customers.Api.csproj --self-contained -r linux-x64 -o /out/efbundle

# One-shot migrator: applies only pending migrations, then exits.
FROM mcr.microsoft.com/dotnet/runtime-deps:10.0 AS migrator
WORKDIR /app
COPY --from=bundle /out/efbundle ./
# efbundle builds the app host at run time, so it needs the base config (no secrets) in its working dir.
COPY src/Customers.Api/appsettings.json ./
USER $APP_UID
ENTRYPOINT ["./efbundle"]

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
COPY --from=build /out/app ./
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Customers.Api.dll"]
