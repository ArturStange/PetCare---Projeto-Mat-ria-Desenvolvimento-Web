# 🐾 PetCare — API REST & Painel de Gestão Veterinária

API REST desenvolvida em **C# (ASP.NET Core Minimal API)** com banco de dados **MySQL** e interface web simples para o gerenciamento de **tutores** e **pets** da clínica veterinária **PetCare**.

O projeto foi estruturado com foco em clareza, simplicidade e segurança: consultas são públicas (para o site e a recepção), enquanto operações de cadastro, alteração e exclusão exigem autenticação por **Token Bearer**.

---

## 👥 Integrantes do Grupo

> Preencha com os dados do seu grupo antes da entrega final:

- **[Nome Completo do Integrante 1]** — RA/Matrícula: `000000`
- **[Nome Completo do Integrante 2]** — RA/Matrícula: `000000`
- **[Nome Completo do Integrante 3]** — RA/Matrícula: `000000`

---

## 🛠️ Tecnologias Utilizadas

- **Linguagem / Runtime:** C# com .NET 8 (ou superior) — ASP.NET Core Minimal API
- **Banco de Dados:** MySQL 8+ (compatível com MariaDB / XAMPP)
- **Driver de Conexão:** `MySqlConnector` (SQL direto com **Prepared Statements / consultas parametrizadas**)
- **Interface Web:** HTML5, CSS3 e JavaScript puro (`Fetch API`), servida diretamente pela própria aplicação
- **Testes de API:** Arquivo `requisicoes.http` (compatível com Visual Studio e extensão *REST Client* do VS Code)

---

## 📁 Estrutura do Projeto

```text
PetCare/
├── PetCare.csproj      # Configurações do projeto C# e dependência MySqlConnector
├── Program.cs          # API REST completa (rotas, autenticação, validações e acesso ao MySQL)
├── banco.sql           # Script que recria o banco petcare do zero com dados de exemplo
├── requisicoes.http    # Coleção de testes cobrindo todas as rotas e códigos de erro
├── README.md           # Documentação do projeto
└── wwwroot/
    └── index.html      # Interface web simples e dinâmica com inspetor HTTP em tempo real
```

---

## ⚙️ Pré-requisitos

Antes de iniciar, verifique se você possui instalados na máquina:

1. **.NET SDK 8.0** (ou mais recente) — verifique com `dotnet --version`
2. **MySQL Server** (pode ser utilizado o MySQL embutido no **XAMPP**)
3. **Visual Studio**, **VS Code** (com a extensão *REST Client* opcional) ou terminal

---

## 🚀 Como Rodar o Projeto

### 1. Clonar o repositório
```bash
git clone <URL_DO_SEU_REPOSITORIO>
cd PetCare
```

### 2. Criar o banco de dados MySQL
1. Inicie o serviço do **MySQL** (no XAMPP, clique em **Start** ao lado de MySQL).
2. Execute o script `banco.sql` de uma das duas formas abaixo:
   - **Via phpMyAdmin:** acesse `http://localhost/phpmyadmin`, vá na aba **Importar**, selecione o arquivo `banco.sql` e clique em **Executar**.
   - **Via terminal:**
     ```bash
     mysql -u root < banco.sql
     ```
> O script executa `DROP DATABASE IF EXISTS petcare` e recria toda a estrutura e os dados de exemplo do zero.

### 3. Conferir a string de conexão (se necessário)
No arquivo `Program.cs`, a conexão padrão está configurada para o ambiente padrão do XAMPP (`root` sem senha):
```csharp
const string connStr = "Server=localhost;Port=3306;Database=petcare;User=root;Password=;";
```
Caso o seu MySQL utilize senha ou outra porta, ajuste os valores de `Password=` e `Port=` nessa linha.

### 4. Restaurar dependências e iniciar a aplicação
No terminal, dentro da pasta `PetCare`, execute:
```bash
dotnet restore
dotnet run
```

Quando o servidor subir, estarão disponíveis:
- **Interface Web (Painel Visual):** `http://localhost:5000`
- **Base da API REST:** `http://localhost:5000/petcare`

---

## 🔑 Usuário de Teste (Login)

O script `banco.sql` já cadastra automaticamente um funcionário para avaliação e testes de autenticação:

| Campo | Valor |
| :--- | :--- |
| **E-mail** | `admin@petcare.com` |
| **Senha** | `123456` |

> A senha nunca é armazenada em texto puro nem retornada em respostas da API. Ela é gravada no banco como hash criptográfico (`SHA-256` com salt).

---

## 🗄️ Banco de Dados e Regra de Exclusão de Tutores

O banco `petcare` possui 4 tabelas relacionais com `PRIMARY KEY`, `FOREIGN KEY`, `UNIQUE` e `NOT NULL`:

- **`tutores`**: `id`, `nome`, `telefone`, `email` *(único)*
- **`pets`**: `id`, `nome`, `especie`, `raca` *(opcional/nula)*, `data_nascimento`, `peso_kg`, `tutor_id` *(FK para `tutores`)*
- **`usuarios`**: `id`, `nome`, `email` *(único)*, `senha_hash`
- **`tokens`**: `id`, `usuario_id` *(FK para `usuarios` com `ON DELETE CASCADE`)*, `token` *(único, 64 caracteres)*, `expira_em`

### Dados iniciais carregados pelo `banco.sql`
- **5 tutores** cadastrados (o tutor de `id = 5`, *Fernanda Lima*, não possui pets vinculados inicialmente para facilitar o teste de exclusão com sucesso `204`).
- **10 pets** distribuídos entre os tutores `1` a `4` (vários tutores possuem mais de um pet).
- **1 usuário** administrador para autenticação.

### Regra escolhida para exclusão de tutores (`ON DELETE RESTRICT`)
Optamos por **impedir a exclusão de um tutor que ainda possua pets cadastrados**, definindo a chave estrangeira `fk_pets_tutor` com `ON DELETE RESTRICT`.

**Justificativa:** Em uma clínica veterinária real, apagar um tutor em cascata (`ON DELETE CASCADE`) poderia causar a perda acidental de prontuários e registros de animais ainda ativos no sistema. Com `ON DELETE RESTRICT`, o banco protege a integridade referencial e a API captura o erro `1451` do MySQL, devolvendo **`409 Conflict`** com a mensagem explicativa:
```json
{
  "detail": "Não é possível excluir um tutor que possui pets cadastrados"
}
```
Para excluir um tutor com pets, é necessário primeiro remover ou transferir os seus animais para outro responsável.

---

## 🔐 Fluxo de Segurança e Autenticação

1. **Login (`POST /petcare/login`)**: valida e-mail e senha (comparando hashes em tempo constante). Em caso de erro em qualquer um dos dois campos, retorna sempre `401` com `"E-mail ou senha inválidos"` para não expor quais e-mails estão cadastrados.
2. **Geração de Token**: ao autenticar, a API gera um token aleatório criptograficamente seguro de **64 caracteres hexadecimais** (`RandomNumberGenerator.GetBytes(32)`), salva na tabela `tokens` com validade de **2 horas** e devolve:
   ```json
   {
     "token": "a1b2c3...",
     "tipo": "Bearer",
     "expira_em": "2026-11-27 17:15:00"
   }
   ```
3. **Verificação Centralizada (`ExigirTokenAsync`)**: todas as rotas protegidas chamam uma única função no início do fluxo, esperando o cabeçalho `Authorization: Bearer <token>`:
   - Sem cabeçalho ou formato inválido → `401` (`"Token não informado"`)
   - Token inexistente ou expirado → `401` (`"Token inválido ou expirado"`)
4. **Logout (`POST /petcare/logout`)**: remove o token da tabela `tokens` e retorna `204`. Qualquer tentativa de reutilização passa a retornar `401`.
5. **Proteção contra SQL Injection**: todas as consultas SQL utilizam exclusivamente parâmetros (`@id`, `@email`, `@nome`, etc.) via `MySqlCommand.Parameters`. Nenhum dado recebido do cliente é concatenado em comandos SQL.

---

## 📡 Rotas da API

Todas as respostas são em **JSON**. Mensagens de erro seguem o padrão `{"detail": "mensagem"}`.

| Método | Rota | Token | Sucesso | Erros Esperados |
| :--- | :--- | :---: | :--- | :--- |
| `POST` | `/petcare/login` | Não | `200` com `token`, `tipo` e `expira_em` | `400`, `401`, `422` |
| `POST` | `/petcare/logout` | **Sim** | `204` Sem conteúdo | `401` |
| `GET` | `/petcare/tutores` | Não | `200` com `total` e lista de tutores | — |
| `GET` | `/petcare/tutores/{id}` | Não | `200` com dados do tutor | `404` |
| `GET` | `/petcare/tutores/{id}/pets` | Não | `200` com total e pets do tutor | `404` |
| `POST` | `/petcare/tutores` | **Sim** | `201` com o tutor e `id` criado | `400`, `401`, `409`, `422` |
| `PUT` | `/petcare/tutores/{id}` | **Sim** | `200` com o tutor alterado | `400`, `401`, `404`, `409`, `422` |
| `DELETE` | `/petcare/tutores/{id}` | **Sim** | `204` Sem conteúdo | `401`, `404`, `409` |
| `GET` | `/petcare/pets` | Não | `200` com lista (aceita `?especie=`) | — |
| `GET` | `/petcare/pets/{id}` | Não | `200` com pet e `tutor_nome` (`JOIN`) | `404` |
| `POST` | `/petcare/pets` | **Sim** | `201` com o pet e `id` criado | `400`, `401`, `422` |
| `PUT` | `/petcare/pets/{id}` | **Sim** | `200` com o pet alterado | `400`, `401`, `404`, `422` |
| `DELETE` | `/petcare/pets/{id}` | **Sim** | `204` Sem conteúdo | `401`, `404` |
| `*` | Qualquer outra rota | — | — | `404` (`Rota não encontrada`) |

---

## ✅ Regras de Validação (`422 Unprocessable Entity`)

Quando os dados enviados não atendem às regras abaixo, a API responde com status **`422`** e a lista detalhada de problemas no campo `erros`:

### Tutor
- **`nome`**: obrigatório, entre `2` e `100` caracteres.
- **`telefone`**: obrigatório.
- **`email`**: formato de e-mail válido e único (e-mail duplicado gera `409 Conflict`).

### Pet
- **`nome`**: obrigatório, entre `2` e `60` caracteres.
- **`especie`**: deve ser exatamente uma das opções: `cachorro`, `gato`, `ave`, `roedor` ou `outro`.
- **`raca`**: opcional (pode ser nula).
- **`peso_kg`**: maior que `0` e menor ou igual a `200`.
- **`data_nascimento`**: formato `AAAA-MM-DD` e não pode ser uma data futura.
- **`tutor_id`**: deve corresponder a um tutor existente na tabela `tutores`.

> Corpos de requisição malformados (que não sejam JSON válido) retornam **`400 Bad Request`**.

---

## 🧪 Como Testar e Apresentar o Projeto

### Opção 1 — Pela Interface Web (`http://localhost:5000`)
A interface conta com um **Inspetor da API** no rodapé que mostra o método, a rota, o código HTTP e o JSON exato devolvido em cada ação:
1. Abra `http://localhost:5000` e navegue pelas abas **Tutores** e **Pets** sem logar (comprova o acesso público de leitura).
2. Clique em **Pets** na linha de um tutor para visualizar os animais vinculados (`GET /tutores/{id}/pets`) e teste o filtro de espécies (`GET /pets?especie=gato`).
3. Tente cadastrar ou excluir um registro **sem fazer login** para demonstrar o bloqueio `HTTP 401 — Token não informado`.
4. Faça login no topo com `admin@petcare.com` / `123456`.
5. Teste validações (`HTTP 422`), exclusão bloqueada do tutor #1 (`HTTP 409`), exclusão permitida do tutor #5 (`HTTP 204`) e operações completas de cadastro e edição.
6. Clique em **Sair (Logout)** para invalidar o token no banco.

### Opção 2 — Pelo arquivo `requisicoes.http`
1. Abra `requisicoes.http` no Visual Studio ou no VS Code (com a extensão **REST Client**).
2. Execute a requisição **2. Login válido** e copie o token retornado para a variável `@token` no topo do arquivo.
3. Execute as demais requisições em ordem para validar todos os cenários de sucesso (`200`, `201`, `204`) e erro (`400`, `401`, `404`, `409`, `422`).
