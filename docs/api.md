# Referência da API v1

**Base local:** `http://localhost:8080/api/v1`. Os caminhos nas tabelas de negócio são relativos a essa base. Por exemplo, `GET /products` corresponde a `GET http://localhost:8080/api/v1/products`. As mesmas operações também estão disponíveis diretamente na raiz, como `GET http://localhost:8080/products`. Uma versão inexistente, como `/api/v9/orders`, retorna `404`.

Envie os corpos em JSON com `Content-Type: application/json`. Depois do login, envie `Authorization: Bearer <accessToken>`. Os IDs são UUIDs. Criações bem-sucedidas retornam `201` com o recurso no corpo e seu endereço em `Location`. Exclusões bem-sucedidas retornam `204` com corpo vazio. A documentação interativa usa o mesmo contrato da aplicação. [Scalar](http://localhost:8080/scalar/) · [Exemplos executáveis](OrderService.http) · [Instalação e contas de demonstração](../README.md#contas-de-demonstração)

## Auth

| Método e caminho | Acesso | Entrada | Sucesso | Erros da operação |
|---|---|---|---|---|
| `POST /auth/token` | Público | `username` e `password` | `200` com `accessToken`, `tokenType` e `expiresIn` em segundos | `400` campos inválidos, `401` credencial inválida, `429` limite de login |

Exemplo de login de demonstração em Development:

```json
{"username":"admin","password":"administrador123"}
```

A resposta tem o formato `{"accessToken":"<JWT>","tokenType":"Bearer","expiresIn":3600}` com a configuração padrão. O nome de usuário aceita até 128 caracteres e a senha de login até 1024. O endpoint valida a senha armazenada e busca o papel da conta. O cliente HTTP envia apenas as credenciais.

## Users

Todas as operações deste grupo exigem **Admin**. O recurso representa uma conta de acesso. A resposta contém `id`, `username`, `role` e `customerId`. O valor de `customerId` é nulo para Admin.

| Método e caminho | Entrada | Sucesso | Erros da operação |
|---|---|---|---|
| `POST /users` | `username`, `password`, `role` e `customerId` opcional para Customer | `201` com a conta | `400` dados inválidos, `409` nome ocupado, `422` cliente informado inexistente |
| `GET /users` | `page` e `pageSize` opcionais | `200` com um array de contas em ordem de nome normalizado | `400` paginação inválida |
| `GET /users/{id}` | ID da **conta** na URL | `200` com a conta | `404` conta inexistente |
| `PUT /users/{id}` | `username` e `role` obrigatórios, `password` e `customerId` opcionais | `200` com a conta atualizada | `400` validação, `404` ausente, `409` conflito, `422` cliente inexistente |
| `DELETE /users/{id}` | ID da conta | `204` | `404` ausente, `409` último administrador ou alteração concorrente |

- `role` aceita exatamente `Admin` e `Customer`. O nome de usuário é único após remover espaços das extremidades e normalizar a caixa. Senhas novas devem ter de 15 a 1024 caracteres.
- Na criação de um `Customer`, informe o `customerId` de um cadastro comercial ou omita o campo para criá-lo junto com a conta. Para `Admin`, omita o vínculo ou envie `null`. Um UUID vazio é inválido.
- No PUT, omitir a senha mantém a atual. Ao manter o papel Customer, omitir o cliente preserva o vínculo. Ao mudar de Admin para Customer, informe um cliente existente ou deixe a API criar um. Ao promover para Admin, o vínculo da conta passa a nulo. Alterações efetivas de perfil ou senha invalidam os JWTs anteriores daquela conta.
- Na listagem, `page` começa em 1 e `pageSize` aceita de 1 a 100. Os padrões são 1 e 20. A resposta é um array, inclusive para uma página vazia. Excluir a conta preserva o cliente comercial e seus pedidos.

Exemplo de cadastro de uma conta vinculada a um cliente do ambiente de demonstração:

```json
{
  "username": "operador.sul",
  "role": "Customer",
  "password": "Senha de exemplo para trocar",
  "customerId": "c7d3f500-1cc0-4c3a-88f2-3a0acdc2e6a1"
}
```

## Customers

O cliente comercial pode existir sem login. Use seu `customerId` em `POST /orders` e ao vincular uma conta em `POST /users`.

| Método e caminho | Acesso | Entrada | Sucesso | Erros da operação |
|---|---|---|---|---|
| `POST /customers` | Admin | `{"name":"Transportadora Sul"}` | `201` com `customerId` e `name` | `400` nome inválido |
| `GET /customers` | Admin vê todos, Customer vê seu cadastro | Sem parâmetros | `200` com array de `customerId`, `name` e `username` | — |
| `GET /customers/{id}` | Admin ou o cliente vinculado | ID do **cliente** | `200` com `customerId` e `name` | `404` ausente ou fora do escopo |
| `PUT /customers/{id}` | Admin | `{"name":"Transportadora Sul Ltda."}` | `200` com o mesmo ID e novo nome | `400` nome inválido, `404` ausente |
| `DELETE /customers/{id}` | Admin | ID do cliente | `204` | `404` ausente, `409 customer.in_use` se houver conta ou pedido vinculado |

O nome comercial deve ter de 1 a 200 caracteres após remover espaços das extremidades e não pode conter caracteres de controle. A lista usa ordem de nome e ID. Para o Admin, `username` informa um dos logins associados (o primeiro em ordem alfabética), ou `null` quando o cliente ainda não tem conta. Para Customer, informa o login da própria conta. A identificação para operações comerciais é sempre `customerId`.

## Products

O recurso contém `productId`, `name`, `unitPrice` e `currency`. O saldo fica no módulo de estoque.

| Método e caminho | Acesso | Entrada | Sucesso | Erros da operação |
|---|---|---|---|---|
| `POST /products` | Admin | `name`, `unitPrice`, `currency` e `initialQuantity` opcional | `201` com o produto e saldo inicial gravado em Estoque | `400` dados inválidos |
| `GET /products` | Admin ou Customer | Sem parâmetros | `200` com array de produtos ativos ordenados por nome e ID | — |
| `GET /products/{id}` | Admin ou Customer | ID do produto | `200` com o produto | `404` inexistente ou arquivado |
| `PUT /products/{id}` | Admin | `name`, `unitPrice` e `currency` | `200` com o produto atualizado | `400` validação, `404` inexistente ou arquivado |
| `DELETE /products/{id}` | Admin | ID do produto | `204` e retirada do catálogo ativo | `404` inexistente ou já arquivado |

Exemplo de criação:

```json
{"name":"Palete","unitPrice":24.50,"currency":"BRL","initialQuantity":10}
```

O nome segue o limite de 200 caracteres. O preço aceita de zero a `9999999999999999.99`, com até duas casas decimais. Use ponto no número JSON. O código de moeda é normalizado para maiúsculas. A quantidade inicial é inteira, maior ou igual a zero, e assume zero quando omitida. O PUT altera os dados comerciais. A baixa e a devolução ocorrem no ciclo do pedido.

Ao arquivar um produto, a API o remove das consultas de catálogo e da seleção para novos pedidos. Os pedidos já criados conservam o preço registrado e podem ser confirmados ou cancelados com o saldo existente.

## Inventory e Currencies

| Método e caminho | Acesso | Entrada | Sucesso | Como usar |
|---|---|---|---|---|
| `GET /stock` | Admin ou Customer | `productId` opcional na query string | `200` com um array de `productId` e `availableQuantity` | Com o filtro, saldo zero continua visível. Um ID válido sem registro retorna `[]`. |
| `GET /currencies` | Admin ou Customer | Sem parâmetros | `200` com `["BRL","USD","EUR"]` | Escolha a moeda dos produtos do pedido. Não há conversão cambial. |

Exemplo: `GET /api/v1/stock?productId=a3c94c63-4c60-4a83-87ba-6f97a261f101`. O saldo representa o instante da leitura. A confirmação verifica novamente a quantidade no PostgreSQL.

## Orders

| Método e caminho | Acesso | Entrada | Sucesso | Erros da operação |
|---|---|---|---|---|
| `POST /orders` | Admin ou Customer vinculado | `customerId`, `currency`, `items` | `201` com cabeçalho e itens em `Placed` | `400` entrada inválida, `403` outro cliente, `422` regra comercial |
| `GET /orders/{id}` | Admin ou Customer vinculado | ID do pedido | `200` com cabeçalho, total e itens | `404` inexistente ou fora do escopo |
| `GET /orders` | Admin ou Customer vinculado | Filtros e paginação abaixo | `200` com página de resumos | `400` filtro inválido, `403` filtro explícito por outro cliente |
| `POST /orders/{id}/confirm` | Admin | ID do pedido, corpo vazio | `200` com o pedido em `Confirmed` | `404` ausente, `409` transição ou concorrência, `422` estoque insuficiente |
| `POST /orders/{id}/cancel` | Admin ou Customer vinculado | ID do pedido, corpo vazio | `200` com o pedido em `Canceled` | `404` ausente ou fora do escopo, `409` transição, concorrência ou limite do saldo na devolução |

**Criação.** Informe ao menos um item, com `productId` ativo e distinto por linha e `quantity` inteira positiva. Todos os produtos devem ter a moeda informada e saldo suficiente. O servidor consulta o preço unitário e calcula `total` pela soma dos subtotais. Uma nova chamada de criação gera outro pedido.

```json
{
  "customerId": "c7d3f500-1cc0-4c3a-88f2-3a0acdc2e6a1",
  "currency": "BRL",
  "items": [{"productId":"a3c94c63-4c60-4a83-87ba-6f97a261f101","quantity":2}]
}
```

**Detalhe.** Criação, consulta por ID, confirmação e cancelamento usam o mesmo formato. Exemplo com preço de demonstração e ID de pedido ilustrativo:

```json
{
  "id": "01980000-0000-7000-8000-000000000001",
  "customerId": "c7d3f500-1cc0-4c3a-88f2-3a0acdc2e6a1",
  "status": "Placed",
  "currency": "BRL",
  "total": 39.80,
  "createdAt": "2026-12-01T15:00:00Z",
  "items": [{
    "productId": "a3c94c63-4c60-4a83-87ba-6f97a261f101",
    "unitPrice": 19.90,
    "quantity": 2,
    "subtotal": 39.80
  }]
}
```

**Listagem.** Os campos de resposta são `items`, `page`, `pageSize`, `totalCount` e `totalPages`. Cada resumo contém `id`, `customerId`, `status`, `currency`, `total`, `createdAt` e `itemCount` (número de linhas). Para obter as linhas e os subtotais, consulte o ID do pedido. A ordenação é decrescente por criação e ID. Uma página além do fim retorna `items: []`.

| Parâmetro de `GET /orders` | Regra |
|---|---|
| `customerId` | UUID opcional. Para Customer, o próprio cliente é aplicado automaticamente. |
| `status` | `Draft`, `Placed`, `Confirmed` ou `Canceled`. O filtro aceita diferenças de maiúsculas e minúsculas. A criação pública sempre gera `Placed`. |
| `from` e `to` | Instantes de criação inclusivos, convertidos para UTC. Use ISO 8601 com fuso, por exemplo `2026-12-01T00:00:00Z`. Quando ambos são enviados, `from` deve ser anterior ou igual a `to`. |
| `page` e `pageSize` | Página a partir de 1, tamanho de 1 a 100. Padrões de 1 e 20. |

**Transições.** Confirmar `Placed` baixa o saldo. Cancelar `Placed` apenas altera o estado. Cancelar `Confirmed` devolve as unidades. Repetir uma operação cujo estado de destino já foi atingido retorna `200` sem nova movimentação. Tentar confirmar um pedido cancelado retorna `409 order.invalid_transition`. A [explicação da transação e da concorrência](decisions.md#pedido-e-estoque) mostra o que ocorre quando dois pedidos disputam a última unidade.

## Erros e limites de chamadas

A API usa `application/problem+json` para erros HTTP. `status` identifica o resultado HTTP, `code` permite ao cliente tratar o caso e `traceId` correlaciona a resposta com a requisição. Erros de domínio podem incluir `detail`. Erros de validação podem incluir `errors` com mensagens por campo.

| HTTP | Exemplo | Ação do consumidor |
|---|---|---|
| `400` | `validation`, JSON ou parâmetro inválido | Corrigir os campos ou o formato da requisição. |
| `401` | `auth.invalid_credentials` no login, `auth.unauthorized` em rota protegida | Conferir as credenciais ou emitir um novo token. |
| `403` | `auth.forbidden` ou `order.forbidden` | Conferir papel e escopo do cliente. |
| `404` | Recurso ausente, pedido de outro cliente ou versão inexistente | Conferir ID, titular e caminho. |
| `409` | `user.username_taken`, `user.last_admin`, `customer.in_use` ou `order.concurrent_update` | Consultar o estado atual antes de decidir se cabe repetir a operação. |
| `422` | `customer.not_found`, `product.not_found`, `order.currency_mismatch` ou `stock.insufficient` na operação comercial | Conferir cadastros, moeda e saldo. |
| `429` | `rate_limit.exceeded` | Aguardar os segundos enviados no cabeçalho `Retry-After`. |

Por padrão, a API aplica limite global de 300 requisições por IP em 60 s. O login permite 5 chamadas por IP em 60 s. A escrita permite 30 por usuário em uma janela deslizante de 60 s. As leituras usam um balde de 20 tokens com reposição de 20 a cada 10 s. As políticas de usuário usam o IP quando a requisição ainda não tem identidade. Saúde e documentação têm a limitação desabilitada.

## Saúde e documentação

Estes caminhos ficam na **raiz do host** e têm acesso público quando mapeados.

| Método e caminho | Resultado |
|---|---|
| `GET /health/live` | `200 Healthy` quando o processo responde. |
| `GET /health/ready` | Verifica a conectividade dos contextos de identidade e comércio. Retorna `200 Healthy` quando pronto e `503` se estiver indisponível. |
| `GET /openapi/v1.json` | Contrato OpenAPI com as rotas de negócio versionadas e o esquema Bearer. Disponível com `ApiDocs:Enabled=true`. |
| `GET /scalar/` | Interface interativa que carrega o OpenAPI. Disponível com a mesma configuração. |
