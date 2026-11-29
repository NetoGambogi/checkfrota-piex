# CheckFrota

Sistema de gestão de frota para pequenas transportadoras. O **app** (Android e Windows) cobre a operação do dia a dia: motoristas registram viagens, abastecimentos e ocorrências (inclusive sem internet). A frota cuida de veículos, rotas e manutenções, o financeiro controla contas, financiamentos e comprovantes, e os dashboards mostram os indicadores. Uma **API REST** central guarda os dados, aplica as regras de negócio e envia as notificações.

| Pasta | Conteúdo |
|---|---|
| [`checkfrota-api/`](checkfrota-api) | Backend: API REST em Laravel |
| [`checkfrota-front/`](checkfrota-front) | Frontend: app .NET MAUI (Android e Windows) |

Documentos complementares:

- **Manuais do usuário**, um por perfil, com prints das telas: [Administrador](docs/manual-usuario/Manual-do-Administrador-CheckFrota.pdf) (completo), [Gestor de frota](docs/manual-usuario/Manual-do-Gestor-de-Frota-CheckFrota.pdf), [Financeiro](docs/manual-usuario/Manual-do-Financeiro-CheckFrota.pdf) e [Motorista](docs/manual-usuario/Manual-do-Motorista-CheckFrota.pdf). Os fontes são os `manual-*.html` de `docs/manual-usuario`, e os PDFs são gerados com `python gerar-pdf.py` (todos) ou `python gerar-pdf.py motorista frota` (só os perfis informados). Requer `pip install pypdf` e o Microsoft Edge ou o Chrome
- [`checkfrota-api/ROLES-E-ACESSO.md`](checkfrota-api/ROLES-E-ACESSO.md): controle de acesso por perfil no backend
- [`checkfrota-front/ROLES-E-ACESSO.md`](checkfrota-front/ROLES-E-ACESSO.md): telas e botões por perfil no app
- [`NOTIFICACOES.md`](NOTIFICACOES.md): quais ações geram notificação e quem recebe
- Documentação interativa da API (Swagger): `http://localhost:8000/docs` com a API rodando (especificação em [`checkfrota-api/public/openapi.json`](checkfrota-api/public/openapi.json))

---

## Sumário

1. [Tecnologias](#tecnologias)
2. [Arquitetura](#arquitetura)
3. [Estrutura de pastas](#estrutura-de-pastas)
4. [Pré-requisitos](#pré-requisitos)
5. [Ambiente de desenvolvimento: backend](#ambiente-de-desenvolvimento-backend)
6. [Ambiente de desenvolvimento: app](#ambiente-de-desenvolvimento-app)
7. [Gerar o APK e instalar em um Android físico](#gerar-o-apk-e-instalar-em-um-android-físico)
8. [Deploy da API em produção](#deploy-da-api-em-produção)
9. [Variáveis de ambiente e configuração](#variáveis-de-ambiente-e-configuração)
10. [Credenciais externas (Google, Firebase, Cloudinary)](#credenciais-externas)
11. [Documentação da API (Swagger)](#documentação-da-api-swagger)
12. [Testes](#testes)
13. [Solução de problemas](#solução-de-problemas)

---

## Tecnologias

**Backend (`checkfrota-api`)**

| Tecnologia | Uso |
|---|---|
| PHP 8.3+ / Laravel 13 | Framework da API |
| Laravel Sanctum | Autenticação por token (expira após 7 dias sem uso) |
| Laravel Socialite + Google OAuth2 | Login com conta Google |
| PostgreSQL 14+ | Banco de dados |
| Fila `database` + Scheduler do Laravel | Envio de notificações e resumo diário de contas a vencer |
| Firebase Cloud Messaging (API HTTP v1) | Notificações push no Android |
| Cloudinary | Armazenamento de comprovantes e fotos de ocorrências |
| Pest 5 | Testes automatizados |
| Swagger UI / OpenAPI | Documentação da API em `/docs` |

**App (`checkfrota-front`)**

| Tecnologia | Uso |
|---|---|
| .NET 10 / .NET MAUI | App multiplataforma (Android e Windows) |
| CommunityToolkit.Mvvm | Padrão MVVM (ViewModels, comandos, mensageria) |
| AndroidX Credential Manager + Google Identity | Login Google nativo no Android |
| OAuth 2.0 Authorization Code + PKCE | Login Google pelo navegador no Windows |
| Firebase Messaging | Recebimento de push no Android |
| AndroidX WorkManager | Envio da fila offline mesmo com o app fechado |
| SecureStorage / Preferences | Token de sessão e cache local |

---

## Arquitetura

```
┌───────────────────────────┐        HTTPS / JSON          ┌──────────────────────────────┐
│  App .NET MAUI            │  Authorization: Bearer token │  API Laravel                 │
│  (Android / Windows)      │ ───────────────────────────▶ │  routes/api.php              │
│                           │                              │   ├─ auth:sanctum            │
│  Views (XAML)             │                              │   ├─ renovar.token           │
│    └─ ViewModels (MVVM)   │                              │   └─ role:admin,frota,...    │
│         └─ Services (HTTP)│                              │  Controllers ─ Models ─ DB   │
│  CacheLocal / FilaOffline │                              │         │                    │
└───────────▲───────────────┘                              └─────────┼────────────────────┘
            │ push                                                   │ jobs (fila)
            │                                                        ▼
     ┌──────┴────────┐       envia notificação        ┌───────────────────────────────┐
     │   Firebase    │ ◀───────────────────────────── │ queue:work / schedule:work    │
     │ Cloud Messaging│                                │ Notifications (banco + FCM)  │
     └───────────────┘                                └───────────────────────────────┘
                                   PostgreSQL ◀── API ──▶ Cloudinary (comprovantes/fotos)
```

**Autenticação.** O app obtém um token do Google (Android: `id_token` via Credential Manager; Windows: código de autorização via navegador + PKCE) e envia para `POST /api/auth/google` ou `POST /api/auth/google/desktop`. A API valida com o Google, cria ou atualiza o usuário e devolve um token Sanctum. Usuários novos entram com o perfil `pendente` e aguardam a aprovação de um `admin`.

**Perfis.** `admin`, `frota`, `financeiro` e `motorista` (mais `pendente`). Cada grupo de rotas é protegido pelo middleware `role:` e cada perfil tem sua área no app.

**Modo offline (motorista).** Ações do motorista feitas sem rede vão para a `FilaOffline` (JSON no armazenamento do app, com anexos), na ordem em que foram criadas. O `SincronizacaoService` envia a fila quando a rede volta. No Android, o WorkManager faz isso mesmo com o app fechado. Cada operação leva um `client_uuid`, então reenviar não gera duplicata.

**Notificações.** As ações relevantes disparam *Notifications* do Laravel, que são enfileiradas, gravadas na tabela `notifications` (sino do app) e enviadas por push via FCM para os aparelhos da tabela `dispositivos`.

**URL da API no app.** Definida em tempo de compilação, sem precisar mudar código:

| Build | Plataforma | URL usada |
|---|---|---|
| Release | todas | `https://checkfrota.netogambogi.cloud/api/` (produção) |
| Debug | Windows | `http://localhost:8000/api/` |
| Debug | Emulador Android | `http://10.0.2.2:8000/api/` (alias do PC host) |
| Debug | Celular físico | `http://<DevApiHost>:8000/api/` (IP do PC na rede) |

A lógica fica em `ResolverBaseUrl()` em [`Services/ApiAuthService.cs`](checkfrota-front/Services/ApiAuthService.cs), e as propriedades `ApiLocal` e `DevApiHost` ficam no [`checkfrota-front.csproj`](checkfrota-front/checkfrota-front.csproj).

---

## Estrutura de pastas

```
checkfrota-piex/
├── README.md                     ← este arquivo
├── NOTIFICACOES.md               ← mapa de notificações
│
├── checkfrota-api/               ← Backend Laravel
│   ├── app/
│   │   ├── Console/Commands/     ← comandos artisan (demo de dados, contas a vencer)
│   │   ├── Http/
│   │   │   ├── Controllers/      ← um controller por recurso (+ Concerns/ com validações reutilizáveis)
│   │   │   └── Middleware/       ← CheckRole (perfis) e RenovarExpiracaoToken (sessão de 7 dias)
│   │   ├── Models/               ← Eloquent (Veiculo, Viagem, Abastecimento, MovimentacaoFinanceira…)
│   │   ├── Notifications/        ← notificações + Channels/FcmChannel (push)
│   │   └── Services/             ← Cloudinary, Firebase e cálculo de consumo
│   ├── config/                   ← configuração (services.php: Google, Cloudinary, Firebase)
│   ├── database/
│   │   ├── migrations/           ← schema do banco
│   │   ├── factories/            ← fábricas para testes
│   │   └── seeders/              ← dados de demonstração (1 ano de operação fictícia)
│   ├── public/openapi.json       ← especificação OpenAPI (servida em /docs)
│   ├── routes/
│   │   ├── api.php               ← todas as rotas REST (/api/...)
│   │   ├── web.php               ← /docs (Swagger UI)
│   │   └── console.php           ← agendamentos (resumo diário às 8h)
│   ├── tests/                    ← testes Pest (Feature/ e Unit/)
│   └── .env.example              ← modelo de variáveis de ambiente
│
└── checkfrota-front/             ← App .NET MAUI
    ├── MauiProgram.cs            ← injeção de dependências e configuração do app
    ├── App.xaml / AppShell.xaml  ← recursos globais e navegação (Shell)
    ├── Views/                    ← páginas XAML (Dashboards/ e Shared/ com componentes reutilizáveis)
    ├── ViewModels/               ← lógica de tela (MVVM)
    ├── Services/                 ← clientes HTTP da API, cache local, fila offline, sincronização
    ├── Models/                   ← DTOs retornados pela API
    ├── Charts/                   ← gráficos desenhados com Microsoft.Maui.Graphics
    ├── Helpers/                  ← utilitários (formatação, limites, ícones)
    ├── Resources/                ← ícone, splash, fontes, imagens e estilos (temas claro/escuro)
    └── Platforms/
        ├── Android/              ← login Google nativo, push (FCM), WorkManager, handlers, manifest
        └── Windows/              ← login Google pelo navegador (PKCE)
```

---

## Pré-requisitos

| Ferramenta | Versão | Necessário para |
|---|---|---|
| [Git](https://git-scm.com/) | qualquer | clonar o repositório |
| [PHP](https://www.php.net/downloads) | 8.3+ (testado com 8.4) | backend |
| [Composer](https://getcomposer.org/) | 2.x | backend |
| [PostgreSQL](https://www.postgresql.org/download/) | 14+ | backend |
| [.NET SDK](https://dotnet.microsoft.com/download/dotnet/10.0) | 10.0.x | app |
| Workloads MAUI | `maui-windows`, `android` | app |
| Android SDK + JDK 17 | instalados pelo Visual Studio ou via `dotnet build -t:InstallAndroidDependencies` | app Android |
| [Visual Studio 2022 17.12+ ou 2026](https://visualstudio.microsoft.com/) com a carga ".NET Multi-platform App UI" | opcional, recomendado | depurar o app |
| Node.js 20+ | opcional | só para `php artisan dev` (sobe tudo de uma vez) |

**Extensões do PHP** (habilite no `php.ini`, removendo o `;` da frente):

| Extensão | Para quê |
|---|---|
| `pdo_pgsql`, `pgsql` | conectar no PostgreSQL |
| `openssl`, `mbstring`, `curl`, `fileinfo`, `zip` | Laravel / Composer / Firebase |
| `pdo_sqlite` | **testes** (rodam em SQLite em memória) |
| `gd` | **testes** de upload de comprovante em imagem |

Confira com `php -m`.

Workloads do MAUI pela linha de comando (dispensável se você instalou pelo Visual Studio):

```powershell
dotnet workload install maui-windows android
```

---

## Ambiente de desenvolvimento: backend

Todos os comandos abaixo são executados em `checkfrota-api/`.

### 1. Instalar dependências e criar o `.env`

```powershell
git clone https://github.com/NetoGambogi/checkfrota-piex.git
cd checkfrota-piex/checkfrota-api
composer install
copy .env.example .env          # Linux/macOS: cp .env.example .env
php artisan key:generate
```

### 2. Criar o banco

Crie no PostgreSQL um banco com o nome de `DB_DATABASE` (padrão `checkfrota-piex`):

```powershell
psql -U postgres -c "CREATE DATABASE \"checkfrota-piex\";"
```

Depois preencha `DB_USERNAME` e `DB_PASSWORD` no `.env` com o usuário e a senha do seu PostgreSQL.

### 3. Preencher as credenciais

No `.env`, preencha no mínimo `GOOGLE_CLIENT_ID`, `GOOGLE_CLIENT_ID_DESKTOP` e `GOOGLE_CLIENT_SECRET_DESKTOP`. Peça os valores ao responsável pelo projeto ou veja [Credenciais externas](#credenciais-externas). Firebase e Cloudinary são opcionais em desenvolvimento:

- Sem Firebase, as notificações aparecem só no sino do app.
- Sem Cloudinary, o envio de comprovantes e fotos retorna erro, e o resto funciona normalmente.

### 4. Criar as tabelas (e, se quiser, dados de demonstração)

```powershell
php artisan migrate
php artisan db:seed     # opcional: 1 ano de operação fictícia (veículos, viagens, financeiro…)
```

> O seeder apaga os dados de operação antes de popular. Ele preserva os usuários reais (Google) e se recusa a rodar com `APP_ENV=production`.

### 5. Subir os processos

Abra **três terminais** em `checkfrota-api/`:

| Terminal | Comando | Função |
|---|---|---|
| 1 | `php artisan serve --host=0.0.0.0 --port=8000` | a API |
| 2 | `php artisan queue:listen --tries=1 --timeout=0` | fila: grava e envia as notificações |
| 3 | `php artisan schedule:work` | agendador: resumo diário de contas a vencer (8h, horário de Brasília) |

Com Node.js instalado, `php artisan dev` sobe os três de uma vez.

> `--host=0.0.0.0` é obrigatório para o celular ou o emulador acessar a API. Sem o terminal 2, nenhuma notificação é gerada: elas ficam paradas na tabela `jobs`.

### 6. Verificar

- `http://localhost:8000/up` deve responder **200**.
- `http://localhost:8000/docs` abre o Swagger com todos os endpoints.

### 7. Tornar-se administrador

O primeiro login cria seu usuário como `pendente`. Depois de entrar pelo app uma vez, promova-o:

```powershell
php artisan tinker --execute 'App\Models\User::where("email", "seu.email@gmail.com")->update(["role" => "admin"]);'
```

A partir daí, você aprova os próximos usuários pelo próprio app (tela de usuários do admin).

---

## Ambiente de desenvolvimento: app

Todos os comandos abaixo são executados em `checkfrota-front/`.

### 1. Arquivo do Firebase (opcional, só para push no Android)

Copie o `google-services.json` do projeto Firebase para `checkfrota-front/Platforms/Android/google-services.json`. Ele **não é versionado**. Sem o arquivo, o app compila e roda normalmente, só não recebe push. Depois de adicionar ou trocar o arquivo, faça **Clean + Rebuild**.

### 2. Apontar para a API certa

Em **Debug**, o app usa a API local (veja a tabela em [Arquitetura](#arquitetura)):

- **Windows** e **emulador Android**: nada a configurar.
- **Celular físico em Debug**: o app precisa do IP do seu PC na rede local. Descubra o IP com `ipconfig` e crie (ou edite) o arquivo `checkfrota-front/checkfrota-front.csproj.user`, que não é versionado:

  ```xml
  <Project>
    <PropertyGroup>
      <DevApiHost>192.168.0.10</DevApiHost>   <!-- IP do seu PC -->
    </PropertyGroup>
  </Project>
  ```

  Acrescente o mesmo IP em [`Platforms/Android/Resources/xml/network_security_config.xml`](checkfrota-front/Platforms/Android/Resources/xml/network_security_config.xml), porque o Android bloqueia HTTP sem TLS fora dessa lista:

  ```xml
  <domain includeSubdomains="false">192.168.0.10</domain>
  ```

  O celular e o PC precisam estar na **mesma rede**, e o firewall do Windows precisa liberar a porta 8000.

- **Debug apontando para a produção**: no mesmo `.csproj.user`, use `<ApiLocal>false</ApiLocal>`.

### 3. Rodar

Pela linha de comando:

```powershell
dotnet build -t:Run -f net10.0-windows10.0.19041.0     # Windows
dotnet build -t:Run -f net10.0-android                 # Android (emulador aberto ou celular conectado)
```

Pelo Visual Studio: abra `checkfrota-front/checkfrota-front.slnx`, escolha o destino ("Windows Machine", um emulador ou um dispositivo) e pressione **F5**.

> Use um emulador **com Google Play**. Imagens sem Play Store não fazem login Google nem recebem push.

---

## Gerar o APK e instalar em um Android físico

O build **Release** aponta sempre para a API de produção (HTTPS), então o APK funciona em qualquer rede, sem configuração de IP.

### 1. Gerar o APK

Em `checkfrota-front/`:

```powershell
dotnet publish -f net10.0-android -c Release -p:AndroidPackageFormat=apk -o ./publish
```

O arquivo gerado é `checkfrota-front/publish/com.companyname.checkfrotafront-Signed.apk`. A pasta `publish/` é ignorada pelo git.

Antes de gerar uma nova versão, aumente `ApplicationDisplayVersion` (versão exibida, ex.: `1.5`) e `ApplicationVersion` (número inteiro, sempre crescente) no `checkfrota-front.csproj`. Sem isso, o Android não instala a atualização por cima da versão anterior.

### 2. Assinatura

Sem configuração adicional, o APK é assinado com a **chave de debug** do .NET (`%LOCALAPPDATA%\Xamarin\Mono for Android\debug.keystore`). Isso serve para instalar manualmente (sideload), mas cada máquina tem uma chave diferente: um APK gerado em outro PC não instala por cima do atual, sendo preciso desinstalar antes.

Para distribuir sempre com a mesma assinatura, crie uma keystore própria **uma única vez** e guarde-a fora do repositório (`*.keystore`/`*.jks` estão no `.gitignore`):

```powershell
keytool -genkeypair -v -keystore checkfrota.keystore -alias checkfrota -keyalg RSA -keysize 2048 -validity 10000
```

Gere o APK passando a keystore. A senha vem de uma variável de ambiente e nunca fica escrita em arquivo:

```powershell
$env:CHECKFROTA_KEY_PASS = "sua-senha"
dotnet publish -f net10.0-android -c Release -p:AndroidPackageFormat=apk -o ./publish `
  -p:AndroidKeyStore=true `
  -p:AndroidSigningKeyStore=C:\caminho\seguro\checkfrota.keystore `
  -p:AndroidSigningKeyAlias=checkfrota `
  -p:AndroidSigningKeyPass=env:CHECKFROTA_KEY_PASS `
  -p:AndroidSigningStorePass=env:CHECKFROTA_KEY_PASS
```

> **Login Google depende da assinatura.** O Google só aceita o login nativo de apps cujo pacote (`com.companyname.checkfrotafront`) e SHA-1 da chave de assinatura estejam cadastrados como client OAuth **Android** no projeto do Google Cloud. Se você trocar de keystore (ou gerar o APK em outra máquina com a chave de debug), cadastre o novo SHA-1. Senão, o login falha com "Login cancelado" ou erro de configuração. Para obter o SHA-1:
>
> ```powershell
> keytool -list -v -keystore checkfrota.keystore -alias checkfrota
> # chave de debug: -keystore "$env:LOCALAPPDATA\Xamarin\Mono for Android\debug.keystore" -alias androiddebugkey -storepass android
> ```

### 3. Instalar no celular

**Opção A: cabo USB + ADB** (recomendado para testes)

1. No celular, ative as **Opções do desenvolvedor**: Configurações → Sobre o telefone → toque 7 vezes em "Número da versão".
2. Em Opções do desenvolvedor, ative a **Depuração USB**.
3. Conecte o cabo e autorize o computador no aviso que aparece no celular.
4. Instale:
   ```powershell
   adb devices                     # o aparelho deve aparecer como "device"
   adb install -r publish\com.companyname.checkfrotafront-Signed.apk
   ```
   O `adb` fica em `platform-tools` do Android SDK (no Visual Studio: *Ferramentas → Android → Prompt de comando do Android ADB*).

**Opção B: copiar o arquivo**

1. Envie o `.apk` para o celular (cabo, Google Drive, WhatsApp, e-mail…).
2. Abra o arquivo no celular. Na primeira vez, o Android pede para permitir **"Instalar apps desconhecidos"** para o app usado para abrir o arquivo (Arquivos, Chrome, Drive…). Permita e volte.
3. Toque em **Instalar**. Se o Play Protect avisar sobre um app desconhecido, escolha **Instalar mesmo assim**.

### 4. Primeiro uso

1. Abra o **CheckFrota** e entre com a conta Google.
2. No Android 13+, toque em **Permitir** quando o app pedir para enviar notificações. Se negar, dá para liberar depois em Configurações → Apps → CheckFrota → Notificações.
3. Contas novas ficam como **pendente** até um administrador aprová-las.

Requisitos do aparelho: **Android 6.0 (API 23) ou superior**, com Google Play Services.

---

## Deploy da API em produção

A API de produção roda em um servidor Linux com PHP 8.3+, PostgreSQL e um servidor web (Nginx ou Apache) apontando para `checkfrota-api/public`.

**Primeira instalação**

```bash
git clone https://github.com/NetoGambogi/checkfrota-piex.git
cd checkfrota-piex/checkfrota-api
composer install --no-dev --optimize-autoloader
cp .env.example .env          # ajuste: APP_ENV=production, APP_DEBUG=false, APP_URL, DB_*, GOOGLE_*, CLOUDINARY_*
php artisan key:generate
# copie a chave do Firebase para storage/app/private/firebase-credentials.json
php artisan migrate --force
php artisan optimize
```

Mantenha **sempre ativos**, além do servidor web:

- o worker da fila: `php artisan queue:work --tries=3` (via Supervisor ou systemd, reiniciando sozinho);
- o agendador: uma entrada no cron `* * * * * cd /caminho/checkfrota-api && php artisan schedule:run >> /dev/null 2>&1`.

**Atualização**

```bash
cd checkfrota-piex && git pull
cd checkfrota-api
composer install --no-dev --optimize-autoloader
php artisan migrate --force
php artisan optimize:clear && php artisan optimize
php artisan queue:restart
```

> Em produção, **nunca** rode `migrate:fresh` nem `db:seed`: eles apagam os dados reais. Faça backup do banco (`pg_dump`) antes de migrações relevantes.

---

## Variáveis de ambiente e configuração

### Backend (`checkfrota-api/.env`)

O modelo completo está em [`checkfrota-api/.env.example`](checkfrota-api/.env.example). Variáveis específicas do projeto:

| Variável | Obrigatória | Descrição |
|---|---|---|
| `APP_KEY` | sim | gerada por `php artisan key:generate` |
| `APP_ENV` / `APP_DEBUG` | sim | `local`/`true` em dev, `production`/`false` em produção |
| `APP_URL` | sim | URL base da API (ex.: `http://localhost:8000`) |
| `SERVER_HOST` | dev | host usado pelo `php artisan dev`/`serve` (`0.0.0.0` libera acesso pela rede) |
| `DB_CONNECTION`, `DB_HOST`, `DB_PORT`, `DB_DATABASE`, `DB_USERNAME`, `DB_PASSWORD` | sim | conexão PostgreSQL (`pgsql`) |
| `GOOGLE_CLIENT_ID` | sim | client OAuth **Web**: valida o `id_token` do login no Android |
| `GOOGLE_CLIENT_SECRET`, `GOOGLE_REDIRECT_URI` | não | client Web, para o fluxo web do Socialite |
| `GOOGLE_CLIENT_ID_DESKTOP`, `GOOGLE_CLIENT_SECRET_DESKTOP` | para Windows | client OAuth **Desktop app**: troca o código do login no Windows |
| `CLOUDINARY_CLOUD_NAME`, `CLOUDINARY_API_KEY`, `CLOUDINARY_API_SECRET` | para anexos | upload de comprovantes e fotos |
| `CLOUDINARY_FOLDER` | não | pasta dos comprovantes (padrão `checkfrota/comprovantes`) |
| `CLOUDINARY_FOLDER_OCORRENCIAS` | não | pasta das fotos de ocorrências (padrão `checkfrota/ocorrencias`) |
| `FIREBASE_CREDENTIALS` | para push | caminho do JSON da conta de serviço (padrão `storage/app/private/firebase-credentials.json`) |
| `QUEUE_CONNECTION` | sim | `database` (a fila usa a tabela `jobs`) |
| `APP_LOCALE`, `APP_FAKER_LOCALE` | não | `pt_BR` |

As demais (`SESSION_*`, `CACHE_*`, `MAIL_*`, `REDIS_*`, `AWS_*`) são padrão do Laravel e não precisam ser alteradas.

### App (`checkfrota-front`)

O app não usa `.env`. A configuração fica em propriedades do MSBuild, que você pode sobrescrever no `checkfrota-front.csproj.user` (local, não versionado) ou com `-p:Nome=Valor` na linha de comando:

| Propriedade | Padrão | Descrição |
|---|---|---|
| `ApiLocal` | `true` em Debug, vazio em Release | `true` usa a API local; caso contrário, a produção |
| `DevApiHost` | definido no `.csproj` | IP do PC na rede, usado pelo celular físico em Debug |
| `ApplicationId` | `com.companyname.checkfrotafront` | pacote Android (precisa bater com o Firebase e o client OAuth Android) |
| `ApplicationDisplayVersion` / `ApplicationVersion` | no `.csproj` | versão exibida / código de versão |

Valores fixos no código (públicos, não são segredos):

- **URL de produção**: `ProducaoUrl` em `Services/ApiAuthService.cs`
- **Client ID Web** (Android): `WebClientId` em `Platforms/Android/Services/GoogleAuthService.cs`. Deve ser o mesmo `GOOGLE_CLIENT_ID` da API.
- **Client ID Desktop** (Windows): `DesktopClientId` em `Platforms/Windows/Services/GoogleAuthService.cs`. Deve ser o mesmo `GOOGLE_CLIENT_ID_DESKTOP` da API.

### Arquivos sensíveis (nunca versionados)

| Arquivo | Onde | Conteúdo |
|---|---|---|
| `.env` | `checkfrota-api/` | segredos da API |
| `firebase-credentials.json` | `checkfrota-api/storage/app/private/` | chave privada da conta de serviço do Firebase: dá controle do projeto |
| `google-services.json` | `checkfrota-front/Platforms/Android/` | configuração do Firebase no app |
| `*.keystore` / `*.jks` | fora do repositório | chave de assinatura do APK |
| `checkfrota-front.csproj.user` | `checkfrota-front/` | ajustes locais de build (IP, etc.) |

---

## Credenciais externas

### Google OAuth (login)

No [Google Cloud Console](https://console.cloud.google.com/) → *APIs e serviços → Credenciais*, o projeto usa três clients OAuth:

| Client | Tipo | Uso | Onde configurar |
|---|---|---|---|
| Web | Web application | validar o `id_token` do login Android | `GOOGLE_CLIENT_ID` (API) + `WebClientId` (app Android) |
| Android | Android | autorizar o app (pacote + SHA-1 da assinatura) a pedir login | só no Console; um por chave de assinatura |
| Desktop | Desktop app | login pelo navegador no Windows | `GOOGLE_CLIENT_ID_DESKTOP`/`GOOGLE_CLIENT_SECRET_DESKTOP` (API) + `DesktopClientId` (app Windows) |

Se algum Client ID mudar, atualize **nos dois lados** (API e app). Senão, o login responde 401.

### Firebase (push)

1. No [Console do Firebase](https://console.firebase.google.com), crie um projeto (pode ser o mesmo projeto do Google Cloud).
2. **App Android**: adicione um app Android com o pacote `com.companyname.checkfrotafront`, baixe o `google-services.json` e coloque-o em `checkfrota-front/Platforms/Android/`. As etapas de Gradle do assistente não são necessárias.
3. **Chave da API**: *Configurações do projeto → Contas de serviço → Gerar nova chave privada*. Salve como `checkfrota-api/storage/app/private/firebase-credentials.json`.
4. Em *Cloud Messaging*, confirme que a **API Firebase Cloud Messaging (V1)** está ativa.

Detalhes, testes e problemas comuns de push: [`NOTIFICACOES.md`](NOTIFICACOES.md).

### Cloudinary (comprovantes e fotos)

Crie uma conta em <https://cloudinary.com>. Em *Settings → API Keys*, copie *Cloud name*, *API Key* e *API Secret* para as variáveis `CLOUDINARY_*` do `.env`.

---

## Documentação da API (Swagger)

Todos os endpoints da API estão descritos em OpenAPI 3.0 e podem ser consultados e testados pelo navegador com o Swagger UI:

| Ambiente | Endereço |
|---|---|
| Local | <http://localhost:8000/docs> (com `php artisan serve` rodando) |
| Produção | <https://checkfrota.netogambogi.cloud/docs> |

A página lista as rotas agrupadas por área (Autenticação, Usuários, Motorista, Veículos, Rotas, Viagens, Abastecimentos, Manutenções, Ocorrências, Financeiro, Dashboards…), com parâmetros, corpo esperado, exemplos de resposta e o perfil exigido. No seletor **Servers**, no topo, escolha se as chamadas vão para a API local ou para a produção.

### Testar rotas autenticadas

Quase todas as rotas exigem o token Sanctum no cabeçalho `Authorization: Bearer <token>`. Para usá-las no Swagger:

1. Gere um token para o seu usuário (em desenvolvimento):
   ```powershell
   php artisan tinker --execute 'echo App\Models\User::where("email", "seu.email@gmail.com")->first()->createToken("swagger")->plainTextToken;'
   ```
2. No Swagger, clique em **Authorize**, cole o token (sem a palavra `Bearer`) e confirme.
3. Abra uma rota, clique em **Try it out** e depois em **Execute**.

O token vale para o perfil (`role`) do usuário: uma rota de outro perfil responde **403**. Ele expira após 7 dias sem uso, como no app. Para revogá-lo, use `POST /logout` com o mesmo token.

> Em produção, as chamadas feitas pelo Swagger alteram dados reais. Prefira testar contra a API local.

### Onde fica e como manter

| Arquivo | Função |
|---|---|
| [`checkfrota-api/public/openapi.json`](checkfrota-api/public/openapi.json) | especificação OpenAPI, escrita à mão |
| [`checkfrota-api/resources/views/docs.blade.php`](checkfrota-api/resources/views/docs.blade.php) | página que carrega o Swagger UI (via CDN) |
| [`checkfrota-api/routes/web.php`](checkfrota-api/routes/web.php) | rota `/docs` |

Ao **criar, alterar ou remover uma rota** em `routes/api.php`, atualize o `openapi.json` na mesma alteração. O teste [`tests/Feature/DocumentacaoApiTest.php`](checkfrota-api/tests/Feature/DocumentacaoApiTest.php) compara as rotas registradas no Laravel com as documentadas e **falha** se houver rota sem documentação ou documentação de rota inexistente:

```powershell
php artisan test --compact tests/Feature/DocumentacaoApiTest.php
```

---

## Testes

Em `checkfrota-api/` (com `pdo_sqlite` e `gd` habilitados no PHP):

```powershell
php artisan test --compact
```

Os testes usam SQLite em memória (`phpunit.xml`) e não tocam no banco PostgreSQL. Para rodar um arquivo ou um teste específico:

```powershell
php artisan test --compact tests/Feature/ViagemControllerTest.php
php artisan test --compact --filter=nome_do_teste
```

Comandos úteis para gerar dados e testar fluxos manualmente:

| Comando | O que faz |
|---|---|
| `php artisan db:seed` | popula 1 ano de operação fictícia |
| `php artisan notificacoes:contas-a-vencer` | dispara agora o resumo de contas a vencer (normalmente às 8h) |
| `php artisan frota:demo` / `financeiro:demo` | cria dados de demonstração só da frota / só do financeiro (`--remover` apaga) |

---

## Solução de problemas

| Sintoma | Causa / solução |
|---|---|
| "Erro inesperado ao fazer login" no celular em Debug | A API não está acessível pela rede: rode `php artisan serve --host=0.0.0.0`, confira o `DevApiHost`/`network_security_config.xml`, a mesma rede Wi-Fi e o firewall da porta 8000 |
| "Login cancelado" na primeira tentativa no Android | Comportamento conhecido do Google Play Services na primeira chamada: tente de novo |
| Login Android sempre falha no APK gerado | SHA-1 da chave de assinatura não cadastrado como client OAuth Android (veja [Assinatura](#2-assinatura)) |
| Login responde 401 | Client ID do app diferente do configurado no `.env` da API |
| App fecha logo depois da tela de abertura (`Resources$NotFoundException`) | APK e DLLs de builds diferentes: desinstale o app, apague `checkfrota-front/bin` e `obj` (com o VS fechado) e compile de novo |
| APK não instala ("App não instalado") | Já existe uma versão assinada com outra chave, ou com `ApplicationVersion` maior: desinstale a anterior ou aumente a versão |
| Notificações não aparecem nem no sino | A fila não está rodando (`php artisan queue:listen`) |
| Aparece no sino, mas não chega push | Falta `firebase-credentials.json`/`FIREBASE_CREDENTIALS`, falta o `google-services.json` no build (Clean + Rebuild), permissão negada ou emulador sem Google Play |
| Testes falham com `could not find driver (Connection: sqlite)` | Habilite `extension=pdo_sqlite` no `php.ini` |
| Testes falham com `GD extension is not installed` | Habilite `extension=gd` no `php.ini` |
