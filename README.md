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

Nenhuma além das padrão do ASP.NET Core (`ASPNETCORE_URLS`, `ASPNETCORE_ENVIRONMENT`).
