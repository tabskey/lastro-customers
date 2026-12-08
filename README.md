# lastro-customers

Serviço de clientes do Lastro: cadastro, autenticação (JWT) e publicação do evento `ClienteCadastrado`. Faz parte do projeto [lastro](https://github.com/tabskey/lastro), onde estão a visão geral, a `ARCHITECTURE.md` e o `ROADMAP.md`.

Estado atual: esqueleto .NET 10 (Minimal API) com Serilog em JSON e `/health`.

Logs: o CPF é mascarado (`***.***.***-NN`) em toda saída de log, inclusive em exceções e nos logs do EF Core.

A configuração do Serilog (`appsettings`) só pode definir `MinimumLevel`: um sink adicionado por config ignoraria o mascaramento do CPF.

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
- `429`: limite de requisições por IP excedido (janela deslizante, padrão 10 por 60 s). Vem com o header `Retry-After` (segundos) e um `ProblemDetails`. O `Retry-After` é o tamanho da janela (60 s por padrão), um limite superior conservador.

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
- `RateLimiting__Register__PermitLimit`, `RateLimiting__Register__WindowSeconds`, `RateLimiting__Register__SegmentsPerWindow`: limite do cadastro por IP (padrões 10, 60 e 6).
- `ForwardedHeaders__KnownNetworks__0` (`__1`, ...): CIDRs dos proxies confiáveis, por exemplo `172.18.0.0/16`. Vazio por padrão. Sem proxy configurado, o `X-Forwarded-For` é ignorado de propósito, para impedir falsificação de IP e burla do rate limit, e vale o IP da conexão direta. O compose/nginx (T-602) precisa configurar essa rede. Em teste local, o localhost pode chegar como `::1`; nesse caso use `::1/128`. O endereço base do CIDR deve ter os bits de host zerados (`10.0.0.0/8`, não `10.0.0.5/8`); um CIDR inválido impede a inicialização.

## Seed de demonstração

Com `Seed__Enabled=true` (padrão `false`), a API cria na subida três clientes de demonstração (`negado`, `basico`, `premium`) pelo mesmo fluxo do cadastro, então `ClienteCadastrado` é publicado e o proposals e o cards reagem normalmente. É idempotente: quem já existe é ignorado. Uma falha no seed é logada (só o tipo da exceção) e não derruba a API. Os logins estão no README do repo `lastro`.

Se o CPF ou o e-mail de um perfil já estiver em uso, o seed ignora esse perfil (é a idempotência); por isso os logins de demonstração exigem um banco limpo.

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

## Docker

`Dockerfile` multi-stage (`dotnet/sdk:10.0` para `dotnet/aspnet:10.0`), roda como usuário não-root e escuta em `8080`. A imagem não leva `appsettings.Development.json` nem segredos: toda a configuração entra por variáveis de ambiente (veja "Variáveis de ambiente").

```bash
docker build -t lastro-customers .
```

O alvo `migrator` gera um bundle de migrations do EF Core (`docker build --target migrator -t lastro-customers-migrator .`). Ele aplica só as migrations pendentes na connection string `ConnectionStrings__Customers` e termina. O compose do repo `lastro` o roda como job de execução única antes da API.

## CI

O GitHub Actions (`.github/workflows/ci.yml`) roda em push na `main` e em PRs: `dotnet format --verify-no-changes`, `dotnet build -warnaserror` e `dotnet test` com coverlet. Falha se a cobertura de linhas ficar abaixo de 80% (todo o código conta, exceto Infrastructure e Program.cs).

Para reproduzir o gate localmente:

```bash
dotnet test /p:CollectCoverage=true
```
