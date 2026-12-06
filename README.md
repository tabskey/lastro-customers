# lastro-customers

Serviço de clientes do Lastro: cadastro, autenticação (JWT) e publicação do evento `ClienteCadastrado`. Faz parte do projeto [lastro](https://github.com/tabskey/lastro), onde estão a visão geral, a `ARCHITECTURE.md` e o `ROADMAP.md`.

Estado atual: esqueleto .NET 10 (Minimal API) com Serilog em JSON e `/health`.

## Como rodar

```bash
dotnet run --project src/Customers.Api
curl http://localhost:5171/health
dotnet test
```

Requer o .NET 10 SDK.

## Variáveis de ambiente

Além das padrão do ASP.NET Core (`ASPNETCORE_URLS`, `ASPNETCORE_ENVIRONMENT`):

- `ConnectionStrings__Customers`: connection string do SQL Server. Em produção ou em qualquer ambiente que não seja dev, use essa variável de ambiente, porque a string do `appsettings.Development.json` serve só para desenvolvimento local.

## Migrations

As migrations ficam em `src/Customers.Api/Infrastructure/Migrations` e **não** são aplicadas na inicialização da API.

```bash
dotnet tool restore
dotnet ef migrations add <Name> -p src/Customers.Api -o Infrastructure/Migrations
dotnet ef database update -p src/Customers.Api
```

## CI

O GitHub Actions (`.github/workflows/ci.yml`) roda em push na `main` e em PRs: `dotnet format --verify-no-changes`, `dotnet build -warnaserror` e `dotnet test` com coverlet. Falha se a cobertura de linhas ficar abaixo de 80% (todo o código conta, exceto Infrastructure e Program.cs).

Para reproduzir o gate localmente:

```bash
dotnet test /p:CollectCoverage=true
```
