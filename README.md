# lastro-customers

Serviço de clientes do Lastro: cadastro, autenticação (JWT RS256 + refresh), seed de demonstração e publicação do evento `ClienteCadastrado`. Faz parte do projeto [lastro](https://github.com/tabskey/lastro), onde estão a visão geral, a `ARCHITECTURE.md` e o `ROADMAP.md`.

Estado atual: .NET 10 (Minimal API) com cadastro, consulta por id, rate limit, outbox no SQL Server, seed, autenticação (login, refresh com rotação, logout, `GET /clientes/{id}` com dono), Serilog em JSON e `/health`.

Logs: o CPF é mascarado (`***.***.***-NN`) em toda saída de log, inclusive em exceções e nos logs do EF Core.

Senha: a política segue o NIST SP 800-63B rev. 4 (15 a 128 caracteres, sem regras de composição), a senha é normalizada em NFC e comparada com uma lista de 10.898 senhas vazadas de 15+ caracteres do [SecLists](https://github.com/danielmiessler/SecLists) (licença MIT, ver [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)); o cadastro também consulta o Pwned Passwords do Have I Been Pwned por k-anonymity (só os 5 primeiros caracteres hexadecimais do SHA-1 saem do serviço, com `Add-Padding`; a resposta é comparada localmente; LGPD: nenhuma senha nem hash completo é enviado, e nem a senha, nem o hash, nem o prefixo vão para o log: o log do HttpClient está desligado para esse cliente), com falha aberta: timeout de 2 s e log de Warning se o serviço estiver fora (`PasswordBreachCheck__Enabled` e `PasswordBreachCheck__TimeoutSeconds` configuram a verificação; dados de [haveibeenpwned.com](https://haveibeenpwned.com/Passwords), ver [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)); o hash usa 210 mil iterações e o corpo do cadastro é limitado a 16 KB. Entidades nunca vão para o log, apenas ids.

Em desenvolvimento a consulta ao Have I Been Pwned vem **desligada** (`appsettings.Development.json`), para quem testa localmente poder usar senhas simples de 15+ caracteres sem depender da internet; o mínimo de 15 caracteres e a lista local continuam valendo. Fora de dev ela vem ligada por padrão. Para testar a consulta localmente: `PasswordBreachCheck__Enabled=true dotnet run --project src/Customers.Api`. Os testes automatizados nunca acessam a internet (usam um handler HTTP falso).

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
curl -i -X POST http://localhost:5171/api/v1/clientes -H 'Content-Type: application/json' \
  -d '{"name":"Maria Silva","cpf":"529.982.247-25","email":"maria@example.com","birthDate":"1990-01-01","monthlyIncome":3500.00,"password":"s3nha-forte"}'
```

- `201`: criado, com `Location` e `{ "id": "..." }`.
- `400`: erro de validação (campos ausentes ou inválidos, menor de 18 anos, renda negativa), no formato `ValidationProblem`.
- `409`: CPF ou e-mail já cadastrado. A mensagem é genérica de propósito, para não revelar qual campo existe.
- `429`: limite de requisições por IP excedido (janela deslizante, padrão 10 por 60 s). Vem com o header `Retry-After` (segundos) e um `ProblemDetails`. O `Retry-After` é o tamanho da janela (60 s por padrão), um limite superior conservador.

`GET /api/v1/clientes/{id}` consulta um cliente pelo id.

```bash
curl -i http://localhost:5171/api/v1/clientes/<id> -H 'Authorization: Bearer <access token>'
```

- `200`: dados do cliente, com o CPF mascarado (`***.***.***-25`). Nunca devolve a senha.
- `404`: cliente não encontrado (ou id que não é GUID).
- `401`: sem header `Authorization: Bearer <access token>` (obtido no login/refresh) ou com token inválido.
- `404`: também quando o id não é o `sub` do token, sem corpo, igual ao cliente inexistente (o chamador não distingue os dois casos).

`POST /api/v1/auth/login` autentica por e-mail e senha.

```bash
curl -i -X POST http://localhost:5171/api/v1/auth/login -H 'Content-Type: application/json' \
  -d '{"email":"maria@example.com","password":"s3nha-forte-e-longa"}'
```

- `200`: `{ "accessToken": "...", "tokenType": "Bearer", "expiresIn": 900 }` (JWT RS256, 15 min) e o refresh token no cookie `lastro_refresh` (`HttpOnly; Secure; SameSite=Strict; Path=/api/v1/auth`, validade de 24 h). Só o SHA-256 do refresh token é gravado no banco.
- `401`: `ProblemDetails` com o título "Credenciais inválidas.", idêntico para e-mail desconhecido, senha errada ou campos ausentes (o e-mail desconhecido também gasta o tempo de uma verificação de hash). A senha não é aparada (trim); o e-mail é aparado e vira minúsculo.
- `429`: limite por IP excedido (janela deslizante, padrão 5 por 60 s), com `Retry-After`.
- Os logs registram só o id do cliente no sucesso e "Login failed" na falha, sem e-mail nem senha.

`POST /api/v1/auth/refresh` troca o refresh token do cookie `lastro_refresh` por um novo par (sem corpo).

```bash
curl -i -X POST http://localhost:5171/api/v1/auth/refresh -b cookies.txt -c cookies.txt
```

- `200`: mesmo corpo do login e um novo cookie. Há rotação: cada refresh token vale uma vez só e o novo fica na mesma família.
- `401`: `ProblemDetails` "Sessão expirada. Faça login novamente." e o cookie é apagado. Vale para cookie ausente, desconhecido, expirado ou cliente inexistente. Reapresentar um token já usado (ou perder a corrida da revogação atômica) é tratado como reuso: toda a família é revogada e um Warning registra só o id do cliente e da família.
- `429`: limite por IP excedido (janela deslizante, padrão 10 por 60 s), com `Retry-After`.
- A rotação (revogar o token antigo e gravar o novo) é uma transação só. Cookie ausente ou vazio dá `401` sem log; token desconhecido, expirado ou de cliente inexistente registra um Warning "Refresh failed".
- Contrato do cliente: refreshes concorrentes com o mesmo cookie contam como reuso e revogam a sessão inteira. Por isso o cliente DEVE serializar o `/auth/refresh` (single-flight): uma promise em andamento por aba e `navigator.locks` entre abas.
- Próximo passo: um tempo de vida absoluto da família (hoje cada rotação renova 24 h, então a sessão pode durar indefinidamente).

`POST /api/v1/auth/logout` revoga o refresh token do cookie `lastro_refresh` e limpa o cookie (sem corpo).

```bash
curl -i -X POST http://localhost:5171/api/v1/auth/logout -b cookies.txt -c cookies.txt
```

- `204`: sempre, inclusive com cookie ausente, desconhecido, expirado ou já revogado (idempotente). O cookie é apagado.
- Revoga a família inteira, ou seja, a sessão toda. O log registra só o id do cliente (Information "Logout for customer").
- `429`: compartilha o limite por IP do refresh, com `Retry-After`.
- Não exige access token: o cookie é `SameSite=Strict` com `Path=/api/v1/auth`, então só chega a rotas de auth do mesmo site.

## Variáveis de ambiente

Além das padrão do ASP.NET Core (`ASPNETCORE_URLS`, `ASPNETCORE_ENVIRONMENT`):

- `ConnectionStrings__Customers`: connection string do SQL Server. Em produção ou em qualquer ambiente que não seja dev, use essa variável de ambiente, porque a string do `appsettings.Development.json` serve só para desenvolvimento local.
- `RabbitMq__Host`, `RabbitMq__Username`, `RabbitMq__Password`: conexão com o RabbitMQ. Os valores do `appsettings.Development.json` servem só para desenvolvimento local; em produção use variáveis de ambiente.
- `Seed__Enabled`: cria os clientes de demonstração na subida (padrão `false`; `true` no compose). Veja "Seed de demonstração".
- `RateLimiting__Register__PermitLimit`, `RateLimiting__Register__WindowSeconds`, `RateLimiting__Register__SegmentsPerWindow`: limite do cadastro por IP (padrões 10, 60 e 6).
- `RateLimiting__Login__PermitLimit`, `RateLimiting__Login__WindowSeconds`, `RateLimiting__Login__SegmentsPerWindow`: limite do login por IP (padrões 5, 60 e 6).
- `RateLimiting__Refresh__PermitLimit`, `RateLimiting__Refresh__WindowSeconds`, `RateLimiting__Refresh__SegmentsPerWindow`: limite do refresh por IP (padrões 10, 60 e 6).
- `ForwardedHeaders__KnownNetworks__0` (`__1`, ...): CIDRs dos proxies confiáveis, por exemplo `172.18.0.0/16`. Vazio por padrão. Sem proxy configurado, o `X-Forwarded-For` é ignorado de propósito, para impedir falsificação de IP e burla do rate limit, e vale o IP da conexão direta. O compose atual não define essa variável porque não há proxy na frente da API; quando o nginx do `lastro-web` entrar, a rede dele precisa ser configurada aqui. Em teste local, o localhost pode chegar como `::1`; nesse caso use `::1/128`. O endereço base do CIDR deve ter os bits de host zerados (`10.0.0.0/8`, não `10.0.0.5/8`); um CIDR inválido impede a inicialização.
- `Jwt__RefreshTokenLifetimeHours`: validade do refresh token e do cookie, em horas (padrão 24).
- `Jwt__PrivateKeyPath`: caminho do PEM da chave privada RSA que assina os JWT (RS256). Caminho relativo vale a partir de `src/Customers.Api`. Em dev, o `appsettings.Development.json` usa `../../../lastro/secrets/jwt-private.pem`, o que pressupõe o repo `lastro` clonado ao lado de `lastro-customers`; caso contrário, defina `Jwt__PrivateKeyPath`. O serviço não sobe sem a chave.

## Seed de demonstração

Com `Seed__Enabled=true` (padrão `false`), a API cria na subida três clientes de demonstração (`negado`, `basico`, `premium`) pelo mesmo fluxo do cadastro, então `ClienteCadastrado` é publicado e o proposals e o cards reagem normalmente. É idempotente: quem já existe é ignorado. Uma falha no seed é logada (só o tipo da exceção) e não derruba a API. Os perfis e as senhas de demonstração estão no README do repo `lastro`.

Se o CPF ou o e-mail de um perfil já estiver em uso, o seed ignora esse perfil (é a idempotência); por isso uma demo limpa exige um banco novo (`docker compose down -v` no repo `lastro`).

## Chaves JWT

Nenhuma chave é versionada: `secrets/` está no `.gitignore` do repo `lastro`. Para gerar as chaves de desenvolvimento (idempotente, nunca sobrescreve):

```bash
../lastro/scripts/dev-keys.sh
```

## Validação de JWT (T-206)

Parâmetros fixos em `JwtValidation.Parameters`: algoritmo RS256, `typ` JWT, issuer `lastro-customers`, audience `lastro`, tolerância de relógio de 30 s. Os claims não são remapeados, então `sub` continua `sub`.

`RequireOwner("<param>")` protege uma rota: 401 sem token ou com token inválido; 404 quando o id da rota não é o `sub` do token (o chamador não distingue "não é seu" de "não existe"). Protege `GET /api/v1/clientes/{id}`.

### Como reaproveitar em proposals e cards

1. Copie `JwtValidation.cs` e `OwnerFilter.cs` e a configuração de autenticação do `Program.cs`.
2. Use uma classe de opções mínima, só com `Issuer` e `Audience` (sem `PrivateKeyPath`).
3. Registre um `RsaSecurityKey` singleton **somente público**, carregado de `Jwt__PublicKeyPath` (`RSA.ImportFromPem` do PEM público; nunca a chave privada). Mantenha a checagem de ≥ 2048 bits e defina `KeyId` com o thumbprint JWK, como o `RsaKeyLoader`.
4. Na configuração copiada do `JwtBearer`, mantenha `IncludeErrorDetails = false` e `MapInboundClaims = false`. Mantenha o mesmo Issuer e Audience.
5. Adicione `.RequireOwner("clienteId")` no GET.

## O que acontece em caso de falha

- **RabbitMQ fora do ar:** o cadastro é confirmado normalmente, o evento `ClienteCadastrado` fica na tabela de outbox e o serviço de entrega o envia quando o broker voltar.
- **Falha no banco ou CPF/e-mail duplicado:** nenhum cliente e nenhum evento são gravados.
- **Entrega at-least-once:** uma mensagem pode chegar mais de uma vez, então os consumidores devem deduplicar (o inbox em proposals, ARCHITECTURE §9).
- O endpoint `/health` reporta o estado do banco e do RabbitMQ.

## Decisões técnicas

- **Outbox transacional (EF Core):** o cliente e o `ClienteCadastrado` são gravados na mesma transação, então nunca existe cliente sem evento.
- **`409` genérico** para CPF ou e-mail duplicado, para não revelar qual dos dois já está cadastrado.
- **Rate limit por IP** com janela deslizante no cadastro, e `X-Forwarded-For` só de proxies confiáveis.
- **LGPD:** CPF mascarado nos logs (inclusive nos do EF Core) e nas respostas; os logs levam ids, nunca a entidade.
- **JWT RS256:** assinado aqui com a chave privada; as outras APIs validam só com a pública. Refresh opaco com hash no banco, rotação e revogação da família no reuso.
- **Senha (NIST SP 800-63B rev. 4):** 15 a 128 caracteres, NFC, blocklist local e Have I Been Pwned por k-anonymity (fail-open).
- **Seed pelo handler de cadastro**, e não por insert direto, para que o proposals e o cards recebam os eventos reais.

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

## Próximos passos

- Endpoint JWKS (`/.well-known/jwks.json`) para distribuir a chave pública e permitir rotação de chaves pelo `kid`.
