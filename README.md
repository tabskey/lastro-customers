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

## Endpoints

`POST /api/v1/clientes` cadastra um cliente.

```bash
curl -i -X POST http://localhost:5000/api/v1/clientes -H 'Content-Type: application/json' \
  -d '{"name":"Maria Silva","cpf":"529.982.247-25","email":"maria@example.com","birthDate":"1990-01-01","monthlyIncome":3500.00,"password":"s3nha-forte"}'
```

- `201`: criado, com `Location` e `{ "id": "..." }`.
- `400`: erro de validação (campos ausentes ou inválidos, menor de 18 anos, renda negativa), no formato `ValidationProblem`.
- `409`: CPF ou e-mail já cadastrado. A mensagem é genérica de propósito, para não revelar qual campo existe.

`GET /api/v1/clientes/{id}` consulta um cliente pelo id.

```bash
curl -i http://localhost:5000/api/v1/clientes/<id>
```

- `200`: dados do cliente, com o CPF mascarado (`***.***.***-25`). Nunca devolve a senha.
- `404`: cliente não encontrado (ou id que não é GUID).
- Por enquanto o endpoint é público; a autenticação JWT e a checagem de dono chegam no T-207.

## Variáveis de ambiente

Além das padrão do ASP.NET Core (`ASPNETCORE_URLS`, `ASPNETCORE_ENVIRONMENT`):

- `ConnectionStrings__Customers`: connection string do SQL Server. Em produção ou em qualquer ambiente que não seja dev, use essa variável de ambiente, porque a string do `appsettings.Development.json` serve só para desenvolvimento local.
- `RabbitMq__Host`, `RabbitMq__Username`, `RabbitMq__Password`: conexão com o RabbitMQ. Os valores do `appsettings.Development.json` servem só para desenvolvimento local; em produção use variáveis de ambiente.

## O que acontece em caso de falha

- **RabbitMQ fora do ar:** o cadastro é confirmado normalmente, o evento `ClienteCadastrado` fica na tabela de outbox e o serviço de entrega o envia quando o broker voltar.
- **Falha no banco ou CPF/e-mail duplicado:** nenhum cliente e nenhum evento são gravados.
- **Entrega at-least-once:** uma mensagem pode chegar mais de uma vez, então os consumidores devem deduplicar (o inbox em proposals, ARCHITECTURE §9).
- O endpoint `/health` reporta o estado do banco e do RabbitMQ.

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
