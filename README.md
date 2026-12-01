# Order Service

API REST de pedidos em C# e .NET 10. Um pedido nasce em `Placed` com os preços do catálogo. A confirmação baixa o estoque e o cancelamento devolve as unidades de um pedido confirmado. A aplicação também permite manter clientes comerciais, produtos e contas de acesso pelo Scalar.

## Subir com Docker

Na pasta que contém [compose.yaml](compose.yaml), execute os comandos abaixo. O pré-requisito é Docker com Docker Compose. O SDK do .NET é necessário para executar a API ou os testes diretamente na máquina.

```powershell
docker compose up -d --build
docker compose ps
Invoke-RestMethod http://localhost:8080/health/ready
```

O Compose inicia o **PostgreSQL 17** e a **API**. O banco passa pelo `pg_isready` antes de a API iniciar. O host aplica as migrations na inicialização. Quando a prontidão retornar `Healthy`, abra o [Scalar](http://localhost:8080/scalar/). O contrato consumido pelo Scalar está no [OpenAPI v1](http://localhost:8080/openapi/v1.json).

| Serviço local | Endereço padrão | Uso |
|---|---|---|
| API | `http://localhost:8080/api/v1` | Rotas de negócio |
| PostgreSQL | `localhost:5432` | Banco `nstech`, usuário `nstech`, senha padrão local `nstech-local-only` |
| Aspire Dashboard, perfil opcional | [Como ativar o painel](#ativar-o-aspire-dashboard) | O comando inicial sobe a API e o banco. O perfil `observability` acrescenta o painel na porta 18888. |

Para ver o motivo de uma falha na inicialização, use `docker compose logs --tail 100 api db`. Para encerrar, use `docker compose down`. O volume `postgres_data` guarda usuários, pedidos e saldos entre execuções.

## Contas de demonstração

**Login de administrador no ambiente local** — usuário `admin` e senha `administrador123`. No Scalar, abra **Auth → POST /api/v1/auth/token**, envie o JSON abaixo, copie apenas o valor de `accessToken` e cole-o no campo **Bearer** da autenticação. No cabeçalho HTTP, o formato é `Authorization: Bearer <accessToken>`.

```json
{"username":"admin","password":"administrador123"}
```

| Usuário | Senha de demonstração | Papel | Cliente vinculado (`customerId`) |
|---|---|---|---|
| `admin` | `administrador123` | `Admin` | Nenhum |
| `cliente.a` | `OrderDemo-ClienteA!2026` | `Customer` | `c7d3f500-1cc0-4c3a-88f2-3a0acdc2e6a1` |
| `cliente.b` | `OrderDemo-ClienteB!2026` | `Customer` | `c7d3f500-1cc0-4c3a-88f2-3a0acdc2e6b2` |

O Compose usa `Development` com `Auth:SeedDemoUsers=true`. Essas contas são criadas quando a tabela de usuários está vazia. Um volume já inicializado preserva suas senhas. A chave JWT padrão de desenvolvimento é gerada a cada inicialização da API. Faça novo login após reiniciar ou alterar a conta.

## Usuário, cliente e permissões

**Users** mantém quem faz login. **Customers** mantém quem compra. Por exemplo, uma transportadora pode ter um cadastro comercial e duas pessoas com logins próprios. O `id` de **Users** identifica uma dessas contas. O `customerId` de **Customers** identifica a transportadora nos pedidos. Para relacioná-los, crie o cliente e informe o `customerId` em `POST /users`. Ao cadastrar uma conta `Customer` sem esse campo, a API cria o cliente comercial na mesma transação.

| Operação | `Admin` | `Customer` |
|---|---|---|
| Gerenciar contas em Users | Todas | Sem acesso |
| Consultar clientes em Customers | Todos | Seu próprio cadastro |
| Criar, atualizar ou excluir clientes e produtos | Permitido | Sem acesso |
| Consultar produtos, moedas e saldo de estoque | Permitido | Permitido |
| Criar, listar, consultar ou cancelar pedidos | Qualquer cliente | Apenas pedidos do seu `customerId` |
| Confirmar pedidos | Permitido | Sem acesso |

## Testar um pedido do início ao fim

No Scalar, com o token do admin, consulte **Customers**, **Products** e **Inventory**. Copie o `customerId` do comprador e o `productId` de um produto com saldo. Use a moeda do próprio produto. O roteiro abaixo usa o catálogo de demonstração e pode ser executado em um único terminal PowerShell.

```powershell
$api = 'http://localhost:8080/api/v1'
$login = Invoke-RestMethod -Method Post -Uri "$api/auth/token" -ContentType 'application/json' -Body '{"username":"admin","password":"administrador123"}'
$headers = @{ Authorization = "Bearer $($login.accessToken)" }

$customers = Invoke-RestMethod "$api/customers" -Headers $headers
$buyer = $customers | Where-Object username -eq 'cliente.a' | Select-Object -First 1
$products = Invoke-RestMethod "$api/products" -Headers $headers
$product = $products | Where-Object name -eq 'Caixa para envio' | Select-Object -First 1
$stockUrl = "$api/stock?productId=$($product.productId)"
Invoke-RestMethod $stockUrl -Headers $headers

$body = @{
    customerId = $buyer.customerId
    currency = $product.currency
    items = @(@{ productId = $product.productId; quantity = 2 })
} | ConvertTo-Json -Depth 4
$order = Invoke-RestMethod -Method Post -Uri "$api/orders" -Headers $headers -ContentType 'application/json' -Body $body
$orderUrl = "$api/orders/$($order.id)"
$order
Invoke-RestMethod -Method Post -Uri "$orderUrl/confirm" -Headers $headers
Invoke-RestMethod -Method Post -Uri "$orderUrl/confirm" -Headers $headers
Invoke-RestMethod $stockUrl -Headers $headers
Invoke-RestMethod "$api/orders?customerId=$($buyer.customerId)&status=Confirmed&page=1&pageSize=20" -Headers $headers
Invoke-RestMethod -Method Post -Uri "$orderUrl/cancel" -Headers $headers
Invoke-RestMethod -Method Post -Uri "$orderUrl/cancel" -Headers $headers
Invoke-RestMethod $orderUrl -Headers $headers
Invoke-RestMethod $stockUrl -Headers $headers
```

Em um banco novo, duas caixas a BRL 19,90 totalizam **BRL 39,80**. O saldo passa de **100 → 98 → 100**. Repetir a confirmação ou o cancelamento mantém o saldo daquela etapa. Já repetir `POST /orders` cria outro pedido. Para testar com um produto criado por você e alternar entre os dois papéis, execute em sequência o [roteiro de requisições HTTP](docs/OrderService.http).

| Produto inicial | `productId` | Preço | Saldo inicial |
|---|---|---|---|
| Caixa para envio | `a3c94c63-4c60-4a83-87ba-6f97a261f101` | BRL 19,90 | 100 |
| Embalagem reforçada | `a3c94c63-4c60-4a83-87ba-6f97a261f102` | BRL 5,00 | 1 |
| Shipping kit | `a3c94c63-4c60-4a83-87ba-6f97a261f103` | USD 25,00 | 50 |

## Referência de endpoints

A [referência da API](docs/api.md) documenta as 23 operações de negócio, os endpoints operacionais, os parâmetros, as respostas e os erros. Os caminhos de negócio aceitam `/api/v1` como prefixo. Os aliases sem prefixo atendem o enunciado, por exemplo `POST /orders`.

| Grupo no Scalar | Operações |
|---|---|
| [Auth](docs/api.md#auth) | Emitir JWT |
| [Users](docs/api.md#users) | Criar, listar, consultar, alterar e excluir contas |
| [Customers](docs/api.md#customers) | Criar, listar, consultar, alterar e excluir clientes comerciais |
| [Products](docs/api.md#products) | Criar, listar, consultar, alterar e retirar produtos do catálogo |
| [Inventory e Currencies](docs/api.md#inventory-e-currencies) | Consultar saldo por produto e códigos de moeda |
| [Orders](docs/api.md#orders) | Criar, confirmar, cancelar, obter detalhes e listar com paginação e filtros |

## Estrutura da solução

| Local | O que procurar |
|---|---|
| [src/Host](src/Host) | `Program.cs`, composição de dependências, rotas, segurança HTTP, telemetria e transações entre módulos |
| [src/Modules/Identity](src/Modules/Identity) e [Customers](src/Modules/Customers) | Credenciais e emissão de tokens em Identity. Cadastros comerciais em Customers |
| [src/Modules/Catalog](src/Modules/Catalog) e [Inventory](src/Modules/Inventory) | Preços em Catalog. Saldo e movimentos de reserva ou devolução em Inventory |
| [src/Modules/Orders](src/Modules/Orders) | Criação, transições, consulta e controle de acesso aos pedidos |
| [src/Shared](src/Shared) | Resultados, erros, contratos comuns e infraestrutura PostgreSQL |
| [tests](tests) | Testes de domínio, aplicação, arquitetura e integração |
| [docs/decisions.md](docs/decisions.md) | Motivos das escolhas, fluxo da rota ao commit, limites dos módulos e comportamento sob concorrência |

Cada módulo organiza seu código em `Api`, `Application`, `Domain` e `Infrastructure`. A solução compila os cinco módulos em um serviço ASP.NET Core. Cada um administra seu próprio modelo EF Core no mesmo PostgreSQL.

## Executar localmente e testar

Com o SDK .NET 10 instalado, é possível usar o banco do Compose e executar o host pelo terminal. Se a API já estiver em Docker, libere primeiro a porta 8080.

```powershell
docker compose stop api
docker compose up -d db
dotnet run --project src/Host --launch-profile http
```

Em outro terminal, execute a suíte a partir da pasta de `Nstech.slnx`.

```powershell
dotnet test
```

Os testes de integração usam Testcontainers para iniciar PostgreSQL isolado. Mantenha o Docker disponível. A suíte cobre as regras de domínio, os limites entre módulos, as permissões, os contratos HTTP e a atomicidade das operações que movem estoque. Para executar apenas os testes de domínio, use `dotnet test tests/Domain/Nstech.Domain.Tests.csproj`.

## Configuração e observabilidade

| Configuração | Uso |
|---|---|
| `NSTECH_API_PORT` e `NSTECH_DB_PORT` | Alteram as portas publicadas pelo Compose. Os padrões são 8080 e 5432. |
| `NSTECH_DB_PASSWORD` | Senha para inicializar o banco do Compose. Volumes existentes conservam a credencial criada no PostgreSQL. |
| `ConnectionStrings__Main` | Conexão do host. Dentro do Compose, a API usa o nome de serviço `db`. Fora dele, o perfil local usa `localhost`. |
| `Jwt__SigningKey` | Chave em Base64 que decodifica para pelo menos 32 bytes. Exigida fora de Development. |
| `Jwt__ExpirationMinutes` | Validade de 1 a 60 minutos. Padrão de 60. |
| `Auth__SeedDemoUsers` e `ApiDocs__Enabled` | O perfil de desenvolvimento habilita as contas de demonstração e o Scalar. Os padrões gerais são `false`. |

### Ativar o Aspire Dashboard

O painel permite seguir uma chamada feita no Scalar até o PostgreSQL. Por exemplo, ao confirmar um pedido é possível ver a duração da requisição e das operações no banco. Os logs JSON da API também estão disponíveis em `docker compose logs api`. [Por que escolhemos o Aspire Dashboard](docs/decisions.md#por-que-usar-o-aspire-dashboard)

Na pasta do projeto, execute os comandos no **mesmo terminal PowerShell**. O primeiro define para onde a API envia a telemetria. O segundo inicia o painel e aplica essa configuração à API, inclusive se ela já estiver em execução.

```powershell
$env:NSTECH_OTLP_ENDPOINT = 'http://dashboard:18889'
docker compose --profile observability up -d
docker compose --profile observability ps
Invoke-RestMethod http://localhost:8080/health/ready
```

Aguarde o serviço `dashboard` aparecer em execução e a API responder `Healthy`. Abra [Traces](http://localhost:18888/traces), procure o serviço `nstech-api` e a requisição que acabou de fazer. A exportação ocorre em lotes e pode levar alguns segundos. Para acompanhar um pedido específico, execute a consulta ou confirmação no Scalar e abra o trace correspondente. Se a API de desenvolvimento foi recriada, faça novo login no Scalar.

O navegador usa a porta **18888**. A API no Compose exporta por gRPC para `http://dashboard:18889`, na rede interna do Docker. Para exportar da API executada fora do Compose, configure `OTEL_EXPORTER_OTLP_ENDPOINT=http://localhost:4317` e `OTEL_EXPORTER_OTLP_PROTOCOL=grpc` no terminal da API.

| Sintoma | Como verificar |
|---|---|
| A API ainda não responde | Veja `docker compose ps` e `docker compose logs api db`. Aguarde `/health/ready` retornar `Healthy`. |
| A porta 18888 não abre | Ative o perfil acima. Confira a porta publicada com `docker compose --profile observability port dashboard 18888` e consulte `docker compose --profile observability logs --tail 50 dashboard`. |
| O painel abre, mas não mostra requisições | Confira a variável `NSTECH_OTLP_ENDPOINT` no terminal que executa o Compose, reaplique o comando de inicialização acima e faça uma nova chamada à API. |
| Uma rota retorna `401` | Entre novamente, copie o novo `accessToken` e confira o cabeçalho Bearer. |
| Uma rota retorna `403` | Confira o papel e o `customerId` da conta. A confirmação do pedido exige Admin. |
| A confirmação retorna `422 stock.insufficient` | Consulte `GET /stock?productId=...`. Outro pedido pode ter consumido o saldo após a criação. |
| Uma chamada retorna `429` | Consulte `Retry-After` na resposta antes de tentar outra vez. |
