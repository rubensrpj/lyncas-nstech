# Decisões técnicas

O [README](../README.md) contém a instalação, as credenciais de teste e um pedido de ponta a ponta. A [referência da API](api.md) detalha os contratos HTTP. Este documento explica onde as regras estão implementadas e por que cada operação tem a fronteira de gravação descrita abaixo.

## Escopo e escolhas do teste

| Decisão | Motivo e consequência |
|---|---|
| C# em .NET 10, ASP.NET Core Minimal API e EF Core | O enunciado aceita .NET 8 ou superior. A solução usa um único framework-alvo e as rotas curtas delegam a execução a serviços resolvidos pela injeção de dependência nativa. O SDK, a imagem de compilação e a imagem de execução usam a mesma versão principal. |
| Um processo com cinco módulos | A confirmação precisa gravar pedido e saldo de maneira atômica. O PostgreSQL local oferece essa garantia numa única transação. Projetos separados mantêm visíveis as dependências de compilação e permitem testar as fronteiras. |
| Cadastro comercial independente da conta | O pedido pertence ao cliente comercial. Esse cliente pode existir antes de qualquer login e continuar existindo depois que alguém perde acesso à conta. |
| Produto, preço e saldo com donos explícitos | O catálogo define o que está à venda e por quanto. O estoque controla quantas unidades podem ser atendidas. O pedido guarda o preço praticado no momento da compra. |
| Estoque baixado na confirmação | Criar um pedido valida a disponibilidade e permite deixá-lo pendente. Como outros pedidos também podem estar pendentes, a confirmação precisa verificar o saldo novamente. |
| PostgreSQL real nos testes de integração | Migrations, chaves estrangeiras, transações entre contextos, isolamento e concorrência por `xmin` dependem do comportamento do provedor. Testcontainers cria o banco de teste. |

O escopo mínimo do enunciado inclui login JWT, as cinco operações de pedido, persistência, testes e execução por Docker. Os cadastros de usuários, clientes e produtos, as consultas de saldo e moedas e o Scalar permitem que o avaliador monte seus próprios cenários. O Compose também inicia o Aspire Dashboard para acompanhar as chamadas desde o primeiro pedido.

## Estrutura

O Order Service é um monólito modular em C# e .NET 10. Um host ASP.NET Core executa a API e compõe cinco módulos. Cada módulo tem um projeto e organiza suas responsabilidades em pastas.

| Projeto | Responsabilidade |
|---|---|
| `Nstech.Host` | Inicialização, rotas, JWT no pipeline HTTP, rate limiting, health checks, OpenAPI, telemetria e composição do EF Core |
| `Nstech.Modules.Orders` | Criação, transições, consulta de pedidos e autorização sobre os pedidos de cada cliente |
| `Nstech.Modules.Catalog` | Produtos e consulta de preços |
| `Nstech.Modules.Customers` | Cadastro comercial dos clientes e consulta do titular do pedido |
| `Nstech.Modules.Inventory` | Saldos e operações de reserva e devolução |
| `Nstech.Modules.Identity` | Contas persistidas, autenticação e emissão do JWT |
| `Nstech.Shared` | Tipos de resultado e erros, conversão HTTP, nomes de claims e configuração comum do PostgreSQL |

Dentro de um módulo, `Domain` contém o modelo e as regras de negócio, `Application` contém os casos de uso e os contratos que eles usam, `Infrastructure` implementa a persistência e as integrações, e `Api` adapta HTTP quando o módulo expõe rotas. Essa divisão aplica a direção de dependências da Clean Architecture. O agrupamento em cinco módulos é uma decisão deste projeto. Pedidos acessa Catálogo e Estoque por contratos C# no mesmo processo. [Guia de arquitetura da Microsoft](https://learn.microsoft.com/en-us/dotnet/architecture/modern-web-apps-azure/common-web-application-architectures#clean-architecture)

Pedidos usa `IProductCatalog` e `IInventory`. Esses contratos trocam IDs, valores e resultados. As entidades e o código EF Core do Catálogo e do Estoque ficam nos respectivos módulos. Identidade, Catálogo e Estoque funcionam sem referência ao módulo de Pedidos. Os testes de arquitetura verificam essas dependências.

## Inicialização

1. O [Program.cs](../src/Host/Program.cs) registra Identidade, Clientes, Catálogo, Estoque e Pedidos. Cada módulo reúne suas dependências em um método. No [OrdersModule.cs](../src/Modules/Orders/OrdersModule.cs), por exemplo, é possível ver quais handlers, validadores e implementações de persistência atendem Pedidos.
2. O host configura a conexão da transação comercial, os serviços HTTP e a telemetria. Depois de `Build()`, monta o pipeline. O JWT é autenticado antes da autorização da rota.
3. O host mapeia os endpoints e chama `ApplyDatabaseMigrationsAsync` antes de começar a atender requisições. Isso permite iniciar o desafio com um único comando do Compose. Em um deploy que exige revisão de SQL ou credenciais específicas para alterar o schema, a documentação do EF Core orienta executar as migrations em uma etapa de publicação. [Aplicação de migrations](https://learn.microsoft.com/en-us/ef/core/managing-schemas/migrations/applying)

O contêiner nativo fornece as dependências pelo construtor. Os registros `AddScoped` têm o tempo de vida da requisição HTTP. O agrupamento por funcionalidade segue a convenção `Add...` do ASP.NET Core. O projeto eShop também mostra a composição da aplicação e o mapeamento de rotas no ponto de entrada. [Injeção de dependência no ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/dependency-injection?view=aspnetcore-10.0#register-groups-of-services-with-extension-methods) · [Program.cs do eShop](https://github.com/dotnet/eShop/blob/main/src/Catalog.API/Program.cs)

| Ponto de entrada no host | Responsabilidade |
|---|---|
| [HostServices.cs](../src/Host/HostServices.cs) | Registra conexão por requisição, coordenação das transações, verificações de prontidão e serviços HTTP. Aplica primeiro as migrations de Identidade e depois as de comércio. |
| [HostEndpoints.cs](../src/Host/HostEndpoints.cs) | Mapeia os grupos versionados, os aliases, as políticas de acesso e as rotas operacionais. |
| [RateLimits.cs](../src/Host/RateLimits.cs) | Define janelas, chaves de partição e a resposta `429` com `Retry-After`. O limitador roda após a autenticação para identificar o usuário. |
| [HttpErrors.cs](../src/Host/HttpErrors.cs) | Converte exceções e respostas HTTP vazias em Problem Details. Erros esperados de aplicação são convertidos pelo [ResultHttpMapper](../src/Shared/Api/ResultHttpMapper.cs). |
| [ApiDocumentation.cs](../src/Host/ApiDocumentation.cs) | Descreve a versão e o esquema JWT no OpenAPI, informa as roles aceitas e publica o Scalar quando habilitado. |
| [Telemetry.cs](../src/Host/Telemetry.cs) | Configura logs JSON e instrumentação do ASP.NET Core e do Npgsql. Com um destino OTLP, exporta os sinais para o coletor. |

## Da rota à persistência

Na criação, a Minimal API lê o JSON como `CreateOrderRequest`, resolve o `CreateOrderHandler` registrado pelo módulo e fornece o token de cancelamento da requisição. A rota entrega o mesmo objeto ao handler, que valida a entrada e cria o pedido. Na confirmação, a rota recebe o ID da URL e chama diretamente o método de aplicação. Estes são os dois pontos de chamada em [OrderEndpoints.cs](../src/Modules/Orders/Api/OrderEndpoints.cs).

```csharp
// POST /orders
var result = await createOrder.HandleAsync(body, cancellationToken);

// POST /orders/{id}/confirm
var confirmed = await orders.ConfirmAsync(id, cancellationToken);
```

- **Domínio.** `OrderRules` valida a criação e as transições de `Order` e calcula o total dos itens. `StockRules` verifica os limites da reserva e da devolução. Essas regras são testáveis sem banco.
- **Aplicação.** O [OrderStatusHandler](../src/Modules/Orders/Application/Orders/OrderStatusHandler.cs) expõe `ConfirmAsync` e `CancelAsync`. As duas operações verificam o acesso e o estado atual do pedido antes de decidir se há movimento de estoque. São chamadas C# explícitas. A instrumentação HTTP começa quando a requisição entra no ASP.NET Core.
- **Persistência e resposta.** O detalhe consulta um pedido com seus itens e aplica o filtro de cliente no banco. Criação, confirmação, cancelamento e detalhe usam `OrderResponse.FromOrder` para devolver o mesmo formato. A listagem usa `Select` para buscar o resumo e a contagem de itens. Paginação e ordenação por data e ID são executadas no PostgreSQL. [Consultas eficientes no EF Core](https://learn.microsoft.com/en-us/ef/core/performance/efficient-querying#project-only-properties-you-need)

### Exemplo de confirmação no código

1. No startup, `AddOrdersModule()` registra `OrderStatusHandler` com `AddScoped`. `AddInventoryModule()` associa `IInventory` a `PostgresInventory`. O host associa `IOrderTransitionTransaction` a `OrderTransitionTransaction`. Esses registros mostram quais implementações o ASP.NET Core deve fornecer à rota.
2. Quando chega `POST /api/v1/orders/{id}/confirm`, o pipeline valida o JWT, aplica o limite de escrita e exige o papel Admin. A Minimal API injeta o handler no parâmetro `orders` de `OrderEndpoints.ConfirmAsync`. A linha que executa o caso de uso é `await orders.ConfirmAsync(id, cancellationToken)`.
3. O handler lê o pedido e verifica o estado. Se já estiver confirmado, devolve a representação atual. Para um pedido em `Placed`, muda o estado em memória e executa a operação através de `IOrderTransitionTransaction`.
4. Dentro da transação, o handler chama `IInventory.ReserveAsync` com os produtos e as quantidades. `PostgresInventory` valida todos os saldos e grava as baixas com o contexto de Estoque. Depois, `OrderRepository.SaveChangesAsync` grava o estado do pedido. [Implementação da baixa](../src/Modules/Inventory/Infrastructure/PostgresInventory.cs)
5. `PostgresTransaction.ExecuteAsync` chama `CommitAsync` quando as duas gravações terminam com sucesso. Se uma delas falhar, a transação é descartada. O trace HTTP começa na entrada da requisição e a instrumentação do Npgsql acompanha os comandos SQL. Essa telemetria funciona também nas rotas com outros serviços de aplicação. [Implementação do commit](../src/Shared/Infrastructure/PostgresTransaction.cs)

## Pedido e estoque

| Operação | Regra |
|---|---|
| Criar | Exige cliente, moeda suportada e itens válidos. Consulta os preços atuais e o saldo. Grava o preço unitário de cada item e a soma dos subtotais. O pedido nasce como `Placed`. |
| Confirmar | Transição de `Placed` para `Confirmed` com baixa de estoque. Repetir a confirmação devolve o pedido confirmado sem nova baixa. |
| Cancelar | Transição de `Placed` ou `Confirmed` para `Canceled`. A devolução acontece quando o pedido estava confirmado. Repetir o cancelamento devolve o pedido cancelado. |
| Consultar | Retorna o pedido e seus itens, respeitando o acesso ao cliente. |
| Listar | Filtra por cliente, status e datas de criação. Página padrão 1, 20 itens por página e máximo de 100. |

Na criação, Pedidos consulta os saldos de todos os produtos em uma única leitura e pergunta ao módulo de Estoque se cada quantidade está disponível. O Estoque aplica a mesma regra na reserva, usando o saldo lido durante a confirmação. Dois pedidos `Placed` podem disputar a última unidade.

Os cinco módulos usam contextos EF Core próprios. `ReserveAsync` e `ReleaseAsync` validam os movimentos e gravam pelo contexto de Estoque. Um consumidor de `IInventory` pode mover saldo sem executar um caso de uso de Pedidos.

Criar um pedido ou cancelar um pedido `Placed` grava exclusivamente em Pedidos e usa a atomicidade padrão de `SaveChangesAsync`. A confirmação de um pedido `Placed` baixa o estoque. O cancelamento de um pedido `Confirmed` devolve o saldo. Nessas duas operações o host fornece os contextos de Pedidos e Estoque por DI para gravar as mudanças juntas. [Composição da transação](../src/Host/Persistence/OrderTransitionTransaction.cs) · [Comportamento padrão das transações no EF Core](https://learn.microsoft.com/en-us/ef/core/saving/transactions#default-transaction-behavior)

`PostgresTransaction` recebe os contextos participantes da operação. Todos precisam compartilhar a mesma instância de conexão ao PostgreSQL. Cada contexto grava suas tabelas. O commit ocorre depois que o fluxo termina com sucesso. O PostgreSQL desfaz as alterações se uma etapa falhar. Um novo módulo pode ter seus próprios fluxos e declarar os participantes de cada transação na composição do host. [Transações entre contextos no EF Core](https://learn.microsoft.com/en-us/ef/core/saving/transactions#cross-context-transaction)

Pedido e saldo usam `xmin` como token de concorrência otimista. Quando outra requisição altera uma dessas linhas, o EF Core detecta o conflito ao gravar. A aplicação descarta os valores lidos e repete a operação com os dados atuais. Se outra chamada já fez a mesma transição, devolve sucesso. O projeto permite uma nova tentativa por requisição e devolve `409` se a disputa persistir. [Conflitos de concorrência no EF Core](https://learn.microsoft.com/en-us/ef/core/saving/concurrency) · [Uso de xmin no Npgsql](https://www.npgsql.org/efcore/modeling/concurrency.html)

Por exemplo, dois clientes tentam confirmar três unidades cada. Com cinco disponíveis, um pedido fica `Confirmed`, o outro continua `Placed` e recebe `422 stock.insufficient`. Restam duas unidades. Com sete disponíveis, ambos podem confirmar e sobra uma unidade. O [teste de integração](../tests/Integration/OrderApiTests.cs) sincroniza as duas gravações e verifica o status persistido dos pedidos e o saldo final.

As tabelas ficam nos schemas `customers` (clientes), `ordering` (pedidos e itens), `catalog` (produtos), `inventory` (saldos) e `identity` (usuários). A migração de separação move as tabelas e preserva os registros existentes e a chave estrangeira de estoque para produto. O `CommerceMigrationsDbContext` reúne esses mapeamentos para aplicar as migrations no startup do host. Seu histórico continua em `ordering.__ef_migrations_history`, preservando as migrations já aplicadas.

## Login e acesso

`POST /auth/token` consulta os usuários do PostgreSQL e verifica a senha por PBKDF2. O banco guarda hash, salt individual e número de iterações. O token contém a identidade, o papel e o cliente associado, quando aplicável. A API valida assinatura, emissor, audiência e expiração em cada requisição protegida.

O salt aleatório faz com que duas contas com a mesma senha tenham hashes diferentes. A derivação PBKDF2-SHA256 usa 600.000 iterações e a verificação compara os bytes em tempo constante. O JWT usa HS256. A validade padrão é 60 minutos e a tolerância de relógio é 30 segundos. [Verificação da senha](../src/Modules/Identity/Infrastructure/PostgresUserCredentialStore.cs) · [Validação do JWT](../src/Modules/Identity/Infrastructure/JwtAuthentication.cs)

O grupo `/orders` exige o papel `Admin` ou `Customer` do JWT validado. A rota de confirmação acrescenta o requisito `Admin` com `RequireRole` do ASP.NET Core. O caso de uso verifica o `customer_id` antes de ler ou alterar pedidos de um cliente. [Grupos de rotas em Minimal APIs](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/minimal-apis/route-handlers?view=aspnetcore-10.0#route-groups) · [Autorização por papéis](https://learn.microsoft.com/en-us/aspnet/core/security/authorization/roles?view=aspnetcore-10.0)

| Valor de `role` | Contas e vínculos de clientes | Pedidos |
|---|---|---|
| `Admin` | Gerencia todas as contas em `/users` e mantém os cadastros de clientes e produtos | Cria, consulta, lista, confirma e cancela pedidos de qualquer cliente |
| `Customer` | Consulta seu próprio cadastro em `/customers` | Cria, consulta, lista e cancela pedidos do seu `customerId` |

Esses são os dois valores aceitos no cadastro e na atualização de contas. Ambos permitem consultar produtos, estoque e moedas. O Scalar apresenta os valores no campo `role` e documenta o fluxo de login em **Auth**. As credenciais de demonstração estão no [README](../README.md#contas-de-demonstração).

A API responde `401` para credencial ou token inválido, `403` quando falta permissão e `404` na consulta de um pedido fora do escopo do usuário. A versão inexistente responde `404`. A criação fora do próprio cliente e o filtro explícito por outro cliente retornam `403`.

As contas de demonstração são adicionadas quando `Auth:SeedDemoUsers=true` em Development e a tabela de usuários está vazia. Assim, uma conta de demonstração renomeada ou excluída pelo administrador mantém essa alteração após a reinicialização.

### Administração de contas

O módulo Identidade expõe o CRUD administrativo em `/users` e `/api/v1/users`. É uma extensão do teste técnico para permitir que o avaliador cadastre contas pelo Scalar. O grupo de rotas exige o papel `Admin`. O login continua em `POST /auth/token`. As consultas retornam apenas `id`, `username`, `role` e `customerId`. O índice único do nome normalizado resolve inclusive criações concorrentes com o mesmo nome.

A tabela `identity.users` armazena a conta de acesso. `id` identifica a conta. A tabela `customers.customers` armazena o cliente comercial, que pode existir antes do primeiro login ou pedido. As contas de papel Customer e os pedidos referenciam esse registro por `customerId`.

Uma conta Customer recebe um novo `customerId` se o administrador omitir o vínculo na criação. Na atualização, omitir esse campo preserva o vínculo de uma conta que continua Customer. Um Admin tem vínculo nulo. A exclusão da conta atinge apenas Identidade. Os pedidos mantêm o identificador de cliente gravado na criação.

O cadastro e a troca de senha geram um salt aleatório por gravação e usam o mesmo PBKDF2-SHA256 do login. A migration adiciona `security_stamp` às contas existentes. O JWT leva essa versão da conta. Depois de validar a assinatura e a expiração, a API faz uma consulta por chave primária para conferir a versão no PostgreSQL. Uma mudança de perfil ou senha troca a versão. Uma exclusão remove a linha. Em ambos os casos, o token anterior passa a receber `401` na próxima requisição. Tokens emitidos antes dessa migration também exigem novo login. [Evento OnTokenValidated do ASP.NET Core](https://learn.microsoft.com/en-us/dotnet/api/microsoft.aspnetcore.authentication.jwtbearer.jwtbearerevents.ontokenvalidated?view=aspnetcore-10.0)

Para remover ou rebaixar um administrador, a persistência verifica se existe outro Admin e grava a mudança em uma transação PostgreSQL com isolamento `Serializable`. Isso preserva pelo menos um administrador mesmo quando duas operações disputam as últimas contas. Um conflito retorna `409`. A criação conjunta de uma conta e um cliente usa uma transação com isolamento Read Committed. [Isolamento de transações no PostgreSQL](https://www.postgresql.org/docs/17/transaction-iso.html#XACT-SERIALIZABLE)

## Consultas para montar um pedido

- `GET /customers` lista `customerId` e `name` dos clientes visíveis ao usuário. O campo `username` mantém a compatibilidade da listagem anterior. Para Admin, ele indica o primeiro nome de usuário em ordem alfabética associado ao cliente, ou nulo quando não há contas. Para Customer, indica a própria conta. O detalhe retorna o cadastro comercial.
- `GET /products` lê do Catálogo o identificador, o nome, o preço unitário e a moeda de cada produto. O preço efetivamente usado no pedido é consultado de novo durante a criação.
- `GET /stock` lê de Estoque os campos `productId` e `availableQuantity`, inclusive quando o saldo é zero. O filtro opcional `?productId=...` retorna uma lista vazia se o produto não tiver registro de estoque. A consulta exibe o saldo no momento da leitura. A confirmação do pedido revalida a quantidade antes da baixa.
- `GET /currencies` expõe a mesma lista de códigos que o domínio usa para validar o pedido. Uma moeda aceita pode ainda não ter produtos cadastrados.

As consultas usam JWT e o limite de leitura. O Scalar expõe as versões com o prefixo `/api/v1`. A descrição de criação do pedido indica onde obter cada valor.

## Manutenção de clientes e produtos

Em `/customers` e `/products`, POST cria e retorna 201 com Location. GET na coleção lista os cadastros, GET por ID consulta o detalhe, PUT atualiza e DELETE retorna 204. A escrita exige Admin. Customer pode ler o próprio cadastro e o catálogo de produtos ativos.

A migration cria um registro comercial para cada identificador que já aparecia em contas ou pedidos. As chaves estrangeiras de usuários e pedidos impedem a exclusão de clientes em uso, inclusive sob concorrência. Um identificador inexistente informado na criação de conta ou pedido retorna 422. Ao criar uma conta Customer sem especificar o cliente, o host grava o novo cliente e a conta em uma transação. Falhas de validação ou conflitos de nome de usuário desfazem as duas gravações.

O cadastro de produto grava no Catálogo e abre o saldo em Estoque na mesma transação, com `initialQuantity` opcional e padrão zero. O PUT substitui nome, preço e moeda. O DELETE marca o produto como arquivado. O filtro de consulta do Catálogo o retira da listagem, do detalhe e da busca de preços para novos pedidos. O Estoque mantém o registro para atender confirmações e devoluções de pedidos anteriores. Cada item de pedido conserva o preço da compra.

## Por que usar o Aspire Dashboard

Durante a confirmação de um pedido, a API consulta o pedido e o saldo e grava em dois módulos. Escolhemos o **Aspire Dashboard em um contêiner local** para mostrar quanto dessa requisição foi gasto no PostgreSQL. O painel recebe traces, logs estruturados e métricas por OTLP. Ele inicia por padrão no Compose para que o avaliador possa abrir o primeiro trace logo após testar a API no Scalar. A API envia telemetria por gRPC para `http://dashboard:18889` e o navegador acessa o painel pela porta 18888. [Guia oficial do painel standalone](https://aspire.dev/dashboard/standalone/)

O download direto do painel pelo Docker Engine retornava `EOF` neste ambiente e interrompia o download do PostgreSQL. O Compose agora obtém o painel pelo BuildKit, que também prepara a API. O build do painel contém apenas `FROM mcr.microsoft.com/dotnet/aspire-dashboard:13.1`. Assim, um único `docker compose up -d --build` prepara os três serviços, inclusive na primeira execução. [Configuração do projeto](../compose.yaml) · [Build inline no Docker Compose](https://docs.docker.com/reference/compose-file/build/#dockerfile_inline)

**De onde vêm os dados.** No startup, `AddHostTelemetry()` registra o serviço `nstech-api`, a instrumentação do ASP.NET Core e a do Npgsql. O ASP.NET Core abre o trace quando recebe a requisição. As operações do Npgsql aparecem como etapas desse mesmo trace. Com o destino OTLP configurado, o exportador envia os sinais em lotes para o dashboard. As métricas incluem dados do runtime e do limitador de requisições. [Configuração da telemetria no host](../src/Host/Telemetry.cs)

**Exemplo na entrevista.** Confirme um pedido `Placed` no Scalar e abra a requisição em **Traces**. Compare a duração total com a das operações no banco. Repita a confirmação e observe a leitura do pedido já confirmado. A primeira chamada movimenta estoque e a segunda retorna o estado persistido. Para verificar a quantidade efetivamente gravada, consulte `GET /stock?productId=...`. Os testes de integração verificam o saldo e o rollback sob concorrência. [Fluxo da confirmação](#exemplo-de-confirmação-no-código)

O painel acrescenta um contêiner e guarda um histórico limitado em memória. Reiniciá-lo descarta a telemetria anterior. Os dados de negócio permanecem no volume do PostgreSQL. A prontidão da API depende do banco e permite que os pedidos continuem funcionando durante uma indisponibilidade do painel. O acesso anônimo ao painel está restrito às portas publicadas em loopback. As rotas de negócio usam JWT. [Configuração e limites do Dashboard 13.1](https://github.com/dotnet/aspire/blob/v13.1.0/src/Aspire.Dashboard/README.md) · [Endereços e inicialização](../README.md#3-suba-os-serviços-e-abra-o-scalar)

## Operação e testes

O histórico das migrations de contas fica em `identity.__ef_migrations_history`. O das migrations de clientes, catálogo, estoque e pedidos fica em `ordering.__ef_migrations_history`. O host aplica Identidade primeiro porque a migração do cadastro comercial aproveita os IDs de clientes que já existiam em usuários e pedidos. Um cliente histórico que só tinha pedidos recebe um nome inicial derivado do ID, editável em Customers.

| Requisito ou decisão | Como conferir |
|---|---|
| Cálculo do total e transições válidas | [OrderTests.cs](../tests/Domain/Orders/OrderTests.cs) e [casos de uso](../tests/Modules/Orders/Application/OrderUseCaseTests.cs) |
| Saldo positivo, reserva e devolução | [StockRulesTests.cs](../tests/Domain/Inventory/StockRulesTests.cs) |
| JWT, escopo por cliente, filtros, paginação, rate limiting e repetição de confirmações | [OrderApiTests.cs](../tests/Integration/OrderApiTests.cs) |
| Gestão de usuários, invalidação dos tokens e proteção do último Admin | [UserApiTests.cs](../tests/Integration/UserApiTests.cs) |
| Cliente sem login, exclusão com vínculos, preço histórico e arquivamento de produtos | [CustomerAndProductApiTests.cs](../tests/Integration/CustomerAndProductApiTests.cs) |
| Transações com PostgreSQL e limites de dependência entre módulos | [PostgresTransactionTests.cs](../tests/Integration/PostgresTransactionTests.cs) e [ModuleBoundariesTests.cs](../tests/Architecture/ModuleBoundariesTests.cs) |

- `docker compose up --build` inicia API, PostgreSQL e Aspire Dashboard. O host aplica as migrations de Identidade e as migrations comerciais no startup.
- O [README](../README.md) cobre execução local e Docker, contas de demonstração, login, criação, consultas, confirmação e cancelamento. O [arquivo HTTP](OrderService.http) reúne as requisições.
- As rotas do enunciado e as equivalentes em `/api/v1` usam os mesmos handlers. O OpenAPI documenta as rotas versionadas.
- O OpenTelemetry do host registra traces HTTP e PostgreSQL e métricas de duração HTTP e runtime. Erros de negócio chegam ao span da requisição com `nstech.error.code`. Logs estruturados saem no console e podem ser exportados via OTLP.
- `dotnet test` cobre domínio, casos de uso, fronteiras dos módulos e integração com PostgreSQL real. Inclui login, acesso por cliente, filtros, paginação, transações e concorrência de estoque.

A injeção dos handlers usa o contêiner padrão do ASP.NET Core. [Documentação de binding nas Minimal APIs](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/minimal-apis/parameter-binding?view=aspnetcore-10.0#parameter-binding-with-dependency-injection)
