# Order Service

API de pedidos em .NET 10. O Docker inicia a API, o PostgreSQL 17 e o Aspire Dashboard para acompanhar as requisições.

## 1. Prepare o ambiente

Use Docker com Compose e contêineres Linux. No Linux, você pode usar o Docker Engine com o plugin Compose. No macOS ou Windows, o Docker Desktop já inclui o Compose. Abra um terminal e entre na pasta do projeto. Se for o primeiro acesso, clone o repositório com os comandos abaixo. [Instalação por sistema operacional](https://docs.docker.com/compose/install/)

```sh
git clone https://github.com/rubensrpj/lyncas-nstech.git
cd lyncas-nstech
```

## 2. Renomeie o arquivo de exemplo e confira os valores

Na pasta que contém `compose.yaml`, renomeie [.env.example](.env.example) para **`.env`**. Faça isso na primeira configuração. Se já tiver um `.env`, abra o arquivo existente.

| Terminal | Comando para renomear |
|---|---|
| Linux ou macOS | `mv -i .env.example .env` |
| Windows (PowerShell) | `Rename-Item .env.example .env` |

Abra o `.env` no seu editor. Por padrão, a API usa a porta **8080**, o PostgreSQL a **5432**, o Aspire a **18888** e a telemetria a **4317**. Mantenha esses valores ou edite o que precisar. O exemplo abaixo muda as portas da API e do banco e define a validade do token em 30 minutos.

```dotenv
NSTECH_API_PORT=8081
NSTECH_DB_PORT=5433
Jwt__ExpirationMinutes=30
```

A senha inicial do PostgreSQL é `nstech-local-only`. Se quiser outra em um banco novo, ajuste `NSTECH_DB_PASSWORD` agora. Um volume existente conserva a senha usada na criação. Salve o `.env` antes de continuar.

## 3. Suba os serviços e abra o Scalar

Com o `.env` pronto, execute na mesma pasta. O Compose lê o arquivo automaticamente.

```sh
docker compose up -d --build
docker compose ps
```

O comando `docker compose ps` mostra três serviços: **`api`** (imagem construída do código), **`db`** (`postgres:17-alpine`) e **`dashboard`** (Aspire). Para listar as imagens usadas pelo projeto, execute `docker compose config --images`. Já `docker image ls` lista todas as imagens armazenadas na máquina, inclusive as de outros projetos e de testes anteriores.

A API aguarda o banco e aplica as migrations automaticamente. Use estes endereços com as portas padrão.

| Para quê | Endereço |
|---|---|
| Ver se a aplicação está pronta | [Prontidão](http://localhost:8080/health/ready) — aguarde `Healthy` |
| Fazer login e testar pedidos | [Abrir o Scalar](http://localhost:8080/scalar/) |
| Ver as requisições e o tempo gasto no banco | [Abrir Traces no Aspire](http://localhost:18888/traces) |

Se definiu `NSTECH_API_PORT=8081` na etapa 2, abra o [Scalar na porta 8081](http://localhost:8081/scalar/). O caminho `/api/v1` sozinho retorna `404`. Ele é o prefixo de rotas como `GET /api/v1/orders`. Para investigar falhas na inicialização, use `docker compose logs --tail 100 api db dashboard`.

<details>
<summary>O Docker mostrou <code>EOF</code> no Aspire e <code>Interrupted</code> no PostgreSQL</summary>

A conexão com o registro da Microsoft foi encerrada enquanto o Docker consultava a imagem do Aspire. O Compose interrompeu a outra transferência. Na pasta do projeto, execute um comando por vez e aguarde cada download terminar.

```sh
docker compose pull db
docker compose pull dashboard
docker compose up -d --build
```

Se apenas `docker compose pull dashboard` continuar retornando `EOF`, o BuildKit também pode buscar a imagem oficial e carregá-la no Docker local. Depois, repita a inicialização.

```sh
echo "FROM mcr.microsoft.com/dotnet/aspire-dashboard:13.1" | docker buildx build --load -t mcr.microsoft.com/dotnet/aspire-dashboard:13.1 -
docker compose up -d --build
```

</details>

## 4. Faça login

No Scalar, abra **Auth → POST /api/v1/auth/token** e envie o JSON abaixo.

```json
{ "username": "admin", "password": "administrador123" }
```

Copie o `accessToken` da resposta e cole no campo de autenticação **Bearer** do Scalar. Para conferir o acesso, execute `GET /api/v1/customers`. Faça login novamente se reiniciar a API com a chave padrão de desenvolvimento.

### Contas de demonstração

| Usuário | Senha local | Acesso |
|---|---|---|
| `admin` | `administrador123` | `Admin` — gerencia cadastros e pode confirmar qualquer pedido |
| `cliente.a` | `OrderDemo-ClienteA!2026` | `Customer` — cria, consulta e cancela os pedidos do cliente A |
| `cliente.b` | `OrderDemo-ClienteB!2026` | `Customer` — mesmas permissões, para o cliente B |

## 5. Teste um pedido

Com o token do admin, use as rotas abaixo no Scalar. Todas têm o prefixo `/api/v1`.

1. Em `GET /customers`, copie o `customerId` de `cliente.a`. Em `GET /products`, localize **Caixa para envio** e copie `productId` e `currency`. Consulte `GET /stock` com esse produto e anote o saldo.
2. Em `POST /orders`, envie o exemplo abaixo e copie o `id` do pedido retornado. Os IDs são do cadastro inicial. Se escolheu outro cliente ou produto, use os valores das consultas.

```json
{
  "customerId": "c7d3f500-1cc0-4c3a-88f2-3a0acdc2e6a1",
  "currency": "BRL",
  "items": [{ "productId": "a3c94c63-4c60-4a83-87ba-6f97a261f101", "quantity": 2 }]
}
```

3. Execute `POST /orders/{id}/confirm` duas vezes e consulte o saldo. Depois, execute `POST /orders/{id}/cancel` duas vezes e consulte de novo. Em um banco novo, o total é **R$ 39,80** e o saldo passa de **100 para 98 e volta a 100**. Repetir a confirmação ou o cancelamento mantém o saldo daquela etapa.
4. Consulte `GET /orders/{id}` para ver o cabeçalho, o total e os itens. No Aspire, abra **Traces**, procure a confirmação do serviço `nstech-api` e veja as operações no PostgreSQL.

## Testes e execução fora do Docker

Com o SDK .NET 10 instalado e o Docker ativo, execute `dotnet test` na raiz. Os testes de integração usam a mesma imagem PostgreSQL 17 da aplicação para criar um banco isolado. O Testcontainers usa a imagem auxiliar `testcontainers/ryuk` para limpar os contêineres da sessão. [Configuração do banco de testes](tests/Integration/PostgresFixture.cs)

Para depurar **a API fora do Docker**, mantenha o banco e o painel nos contêineres e inicie o host local. O perfil de desenvolvimento usa o PostgreSQL em `localhost:5432`. [Configuração local](src/Host/appsettings.Development.json)

```sh
docker compose stop api
docker compose up -d db dashboard
dotnet run --project src/Host --launch-profile http -e OTEL_EXPORTER_OTLP_ENDPOINT=http://localhost:4317 -e OTEL_EXPORTER_OTLP_PROTOCOL=grpc
```

Se mudou a porta do banco para 5433 no `.env`, acrescente `-e "ConnectionStrings__Main=Host=localhost;Port=5433;Database=nstech;Username=nstech;Password=nstech-local-only"` ao comando `dotnet run`, ajustando a senha se necessário. O Compose lê o arquivo `.env`. O argumento `-e` configura o processo local da API nos três sistemas. [Referência do dotnet run](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-run#options)

Para encerrar os serviços do Docker, execute `docker compose down`. O volume do PostgreSQL preserva os dados.

## Documentação

- [Referência da API](docs/api.md) — endpoints, permissões, filtros e erros.
- [Requisições HTTP executáveis](docs/OrderService.http) — login, cadastros e ciclo completo do pedido.
- [Decisões técnicas](docs/decisions.md) — estrutura dos módulos, reserva de estoque, concorrência e escolha do Aspire.
