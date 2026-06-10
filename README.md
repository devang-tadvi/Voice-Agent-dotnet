# Voice Agent - ERP System (.NET)

Automated voice agent for ERP system built with ASP.NET Core 8. Handles outbound customer feedback calls and inbound order placement via phone.

---

## Features

### Feature 1: Outbound Feedback Calls
Agent calls customers and collects product satisfaction feedback via speech recognition.

**Flow:**
```
Your System                    Twilio                     Customer
    │                            │                          │
    ├── POST /api/calls/initiate─▶│                          │
    │                            ├── Outbound Call ─────────▶│
    │                            │◀── Customer Answers ──────┤
    │◀── POST /api/voice/welcome─┤                          │
    │── TwiML (Ask Q1) ─────────▶│── "Rate 1-5" ──────────▶│
    │                            │◀── "4" ──────────────────┤
    │◀── POST /api/voice/question┤                          │
    │── (OpenAI parses "4"→ 4)   │                          │
    │── TwiML (Ask Q2) ─────────▶│── "Rate quality" ──────▶│
    │   ... continues Q3-Q5 ...  │                          │
    │── Save to SQL Server       │                          │
    │── TwiML (Thank you, bye)──▶│── Hangup ───────────────▶│
```

### Feature 2: Inbound Order Calls
Customers call your Twilio number to place orders. Agent captures item details via speech.

**Flow:**
```
Customer                       Twilio                     Your System
    │                            │                          │
    ├── Dials your number ──────▶│                          │
    │                            ├── POST /api/inbound/answer▶│
    │                            │◀── TwiML (Ask name) ─────┤
    │◀── "What's your name?" ────┤                          │
    ├── "John" ─────────────────▶│── POST /collect-name ───▶│
    │                            │◀── TwiML (Ask order) ────┤
    │◀── "What to order?" ───────┤                          │
    ├── "10 kg of rice" ────────▶│── POST /collect-item ───▶│
    │                            │   (OpenAI extracts:      │
    │                            │    item=rice, qty=10,    │
    │                            │    unit=kg)              │
    │◀── "Add more? yes/no" ─────┤◀── TwiML ───────────────┤
    ├── "No" ───────────────────▶│── POST /confirm ────────▶│
    │                            │   Save to SQL Server      │
    │◀── "Order confirmed!" ─────┤◀── TwiML (Goodbye) ─────┤
```

### Feature 3: Vapi Voice Agent (Alternative AI-Powered Flow)

Vapi provides a fully managed conversational AI layer. Instead of TwiML step-by-step webhooks, Vapi handles the entire conversation autonomously using an LLM, then calls your server with extracted data.

**Flow (Vapi Outbound Feedback):**
```
Your System                      Vapi                       Customer
    │                              │                          │
    ├── POST /api/vapi/calls/feedback──▶│                          │
    │                              ├── Outbound Call ─────────▶│
    │                              │   (Vapi manages full      │
    │                              │    conversation using      │
    │                              │    GPT-4o + ElevenLabs)    │
    │                              │◀── Natural conversation ──┤
    │◀── POST /api/vapi/webhook ───┤   (saveFeedback function) │
    │   Save to SQL Server         │                          │
    │                              ├── "Thank you! Goodbye" ──▶│
```

**Flow (Vapi Inbound Order):**
```
Customer                         Vapi                       Your System
    │                              │                          │
    ├── Calls Vapi number ────────▶│                          │
    │                              │   (Full AI conversation:  │
    │◀── "Hi! What's your name?"──┤    asks name, items,      │
    ├── "John, 10kg rice" ────────▶│    confirms, etc.)        │
    │◀── "Anything else?" ─────────┤                          │
    ├── "No thanks" ──────────────▶│                          │
    │                              ├── POST /api/vapi/webhook─▶│
    │                              │   (saveOrder function)    │
    │◀── "Order placed!" ──────────┤   Save to SQL Server      │
```

**Vapi vs Twilio approach:**

| Aspect | Twilio (manual) | Vapi (managed) |
|--------|----------------|----------------|
| Conversation | Step-by-step TwiML | Free-flowing AI conversation |
| Voice quality | Polly (robotic) | ElevenLabs (human-like) |
| Latency | Multiple webhook round-trips | Single connection, ~500ms |
| Flexibility | Full control over each step | LLM decides conversation flow |
| Error handling | You handle silence/no-input | Vapi retries/rephrases |
| Code required | Multiple webhook endpoints | 1 webhook for function results |

---

## Tech Stack

| Component | Technology |
|-----------|------------|
| Framework | ASP.NET Core 8 (Web API) |
| Language | C# 12 |
| Database | SQL Server + Entity Framework Core 8 |
| Telephony (Option A) | Twilio Voice API (SDK v7.x) |
| Telephony (Option B) | Vapi Conversational AI |
| AI/NLP | OpenAI GPT-4o-mini (via REST API) |
| Voice | ElevenLabs (via Vapi) / Amazon Polly (via Twilio) |
| API Docs | Swagger / OpenAPI |

---

## Project Structure

```
VoiceAgent/
├── Controllers/
│   ├── CustomersController.cs        # Customer CRUD
│   ├── CallsController.cs            # Initiate outbound feedback calls (Twilio)
│   ├── VoiceController.cs            # Twilio webhooks: feedback Q&A flow
│   ├── InboundController.cs          # Twilio webhooks: inbound order flow
│   ├── VapiController.cs             # Vapi: assistants, calls, webhook
│   ├── FeedbacksController.cs        # View feedback records + statistics
│   └── OrdersController.cs           # View/manage orders + statistics
├── Models/
│   ├── AppDbContext.cs               # EF Core DbContext with Fluent API config
│   ├── Customer.cs                   # Customer entity
│   ├── FeedbackCall.cs               # Call tracking entity
│   ├── Feedback.cs                   # Feedback results entity
│   └── Order.cs                      # Order entity
├── Services/
│   ├── OpenAIService.cs              # GPT: parse ratings, extract orders, sentiment
│   ├── TwilioService.cs              # Twilio: initiate outbound calls
│   ├── VapiService.cs                # Vapi: create assistants, initiate calls
│   ├── FeedbackCollectionService.cs  # In-memory state for ongoing feedback calls (Twilio)
│   └── OrderCollectionService.cs     # In-memory state for ongoing order calls (Twilio)
├── DTOs/
│   └── Dtos.cs                       # Request/response data transfer objects
├── Program.cs                        # Application entry point + DI configuration
├── appsettings.json                  # Configuration (connection strings, API keys)
├── appsettings.Development.json      # Dev-specific settings
└── VoiceAgent.csproj                 # Project file with NuGet dependencies
```

---

## Prerequisites

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- [SQL Server](https://www.microsoft.com/en-us/sql-server/sql-server-downloads) (LocalDB, Express, or full)
- [Twilio Account](https://www.twilio.com/try-twilio) with a phone number
- [OpenAI API Key](https://platform.openai.com/api-keys)
- [ngrok](https://ngrok.com/download) (for local development only)

---

## Setup & Installation

### Step 1: Clone / Navigate to Project

```bash
cd "VOICE AGENT dotnet\VoiceAgent"
```

### Step 2: Restore Dependencies

```bash
dotnet restore
```

### Step 3: Configure External Services

This project depends on three external providers. Complete each block below, then paste the resulting credentials into [appsettings.json](VoiceAgent/appsettings.json) (full template at the end of this step).

---

#### 3.1 Twilio (required for Twilio-based feedback + inbound order flows)

Used by [Services/TwilioService.cs](VoiceAgent/Services/TwilioService.cs) and the `VoiceController` / `InboundController` webhooks.

1. **Create an account** at [twilio.com/try-twilio](https://www.twilio.com/try-twilio). Trial accounts work but can only call verified numbers — upgrade to remove the limit.
2. **Copy Account SID & Auth Token** from the [Twilio Console](https://console.twilio.com) home page → *Account Info* panel.
3. **Buy a voice-capable phone number**: Console → *Phone Numbers* → *Manage* → *Buy a number* → enable the **Voice** capability filter. Use the number in **E.164 format** (e.g. `+12025551234`).
4. **Verify destination numbers (trial only)**: Console → *Phone Numbers* → *Verified Caller IDs* → add each customer phone you want to call.
5. **Configure webhooks on the number**: Console → *Phone Numbers* → *Active Numbers* → click your number → *Voice Configuration*:

   | Setting | Method | URL |
   |---------|--------|-----|
   | A call comes in | `HTTP POST` | `{BaseUrl}/api/inbound/answer` |
   | Call status changes | `HTTP POST` | `{BaseUrl}/api/voice/status` |

   Replace `{BaseUrl}` with your public HTTPS URL (your ngrok URL in dev, your domain in production — see Step 5). Save.

6. **Map credentials → `appsettings.json`**:

   | Config key | Twilio source |
   |------------|---------------|
   | `Twilio:AccountSid` | Console home → Account SID (starts with `AC...`) |
   | `Twilio:AuthToken` | Console home → Auth Token (click *Show*) |
   | `Twilio:PhoneNumber` | The purchased number in E.164, e.g. `+12025551234` |

> **Note:** Twilio webhooks **require HTTPS** and a publicly reachable URL. `localhost` will not work — use ngrok in dev (Step 5).

---

#### 3.2 OpenAI (required — used for rating parsing, sentiment, order extraction)

Used by [Services/OpenAIService.cs](VoiceAgent/Services/OpenAIService.cs). Default model is `gpt-4o-mini` (cheap, fast).

1. **Create / sign in** at [platform.openai.com](https://platform.openai.com).
2. **Add billing**: *Settings* → *Billing* → *Add payment method*. Free trial credits expire — you must have an active paid balance for API calls to succeed.
3. **(Optional) Set a usage cap** to prevent runaway spend: *Settings* → *Billing* → *Usage limits*.
4. **Create an API key**: [platform.openai.com/api-keys](https://platform.openai.com/api-keys) → *Create new secret key*. Copy it **immediately** (it is shown only once). Keys start with `sk-...`.
5. **Confirm `gpt-4o-mini` access**: *Settings* → *Limits*. New accounts on Tier 1 already have access.
6. **Map credential → `appsettings.json`**:

   | Config key | Source |
   |------------|--------|
   | `OpenAI:ApiKey` | The `sk-...` secret key from step 4 |

> **Note:** If `OpenAI:ApiKey` is empty the service silently degrades — ratings return `null`, sentiment defaults to `neutral`, and order extraction returns the raw transcript. Always set it for production.

---

#### 3.3 Vapi (optional — only required if you use the AI-managed call flow)

Used by [Services/VapiService.cs](VoiceAgent/Services/VapiService.cs) and [Controllers/VapiController.cs](VoiceAgent/Controllers/VapiController.cs). Skip this section if you only use the Twilio flow.

1. **Create an account** at [vapi.ai](https://vapi.ai) and open the [Vapi dashboard](https://dashboard.vapi.ai).
2. **Generate an API key**: dashboard → *API Keys* → *Create Key* → copy the **Private Key** (server-side calls require the private key, not the public one).
3. **Provision a phone number** — choose one of:
   - **Buy from Vapi**: dashboard → *Phone Numbers* → *Buy Number* (fastest).
   - **Bring Your Own Twilio number**: dashboard → *Phone Numbers* → *Import from Twilio* → paste your Twilio Account SID, Auth Token, and Twilio number. Vapi will reconfigure the Twilio webhooks for you.

   After creation, copy the **Phone Number ID** (a UUID, e.g. `1234abcd-...`). This is **not** the phone number itself.
4. **Create assistants**. Two ways:
   - **Programmatic (recommended)** — after starting the app:
     ```bash
     curl -X POST {BaseUrl}/api/vapi/assistants/feedback
     curl -X POST {BaseUrl}/api/vapi/assistants/order
     ```
     Each returns an `assistantId`. The endpoints in [Services/VapiService.cs](VoiceAgent/Services/VapiService.cs) pre-configure the system prompt, ElevenLabs voice (`21m00Tcm4TlvDq8ikWAM` / *Rachel*), tools (`saveFeedback`, `saveOrder`), and the `serverUrl` pointing to `{BaseUrl}/api/vapi/webhook`.
   - **Manual** — dashboard → *Assistants* → *Create* — and set the *Server URL* to `{BaseUrl}/api/vapi/webhook`.
5. **Wire the inbound number to an assistant** (only needed for inbound order calls): dashboard → *Phone Numbers* → select the number → *Inbound Settings* → set *Assistant* to your **order** assistant.
6. **Confirm the server webhook URL** on each assistant: dashboard → *Assistants* → select assistant → *Server URL* must equal `{BaseUrl}/api/vapi/webhook`. The webhook receives `function-call`, `end-of-call-report`, and status events.
7. **Map credentials → `appsettings.json`**:

   | Config key | Source |
   |------------|--------|
   | `Vapi:ApiKey` | Private API key from step 2 |
   | `Vapi:PhoneNumberId` | UUID of the Vapi phone number from step 3 |
   | `Vapi:AssistantId` | Default assistant ID from step 4 (used when the request body omits one) |

> **Note:** ElevenLabs and the LLM provider are billed through Vapi — you do **not** need separate ElevenLabs/OpenAI keys for the Vapi path. The `OpenAI:ApiKey` above is only used by the Twilio flow.

---

#### 3.4 Final `appsettings.json`

Paste your collected values into [appsettings.json](VoiceAgent/appsettings.json):

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=localhost;Database=VoiceAgentDB;User Id=sa;Password=YourPassword123;TrustServerCertificate=True;"
  },
  "Twilio": {
    "AccountSid": "ACxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxx",
    "AuthToken": "your_auth_token_here",
    "PhoneNumber": "+12025551234"
  },
  "OpenAI": {
    "ApiKey": "sk-xxxxxxxxxxxxxxxxxxxxxxxx"
  },
  "Vapi": {
    "ApiKey": "your-vapi-private-key",
    "PhoneNumberId": "uuid-of-vapi-phone-number",
    "AssistantId": "uuid-of-default-assistant"
  },
  "App": {
    "BaseUrl": "https://your-ngrok-url.ngrok.io"
  }
}
```

> **Security:** never commit real credentials. For production use environment variables, Azure Key Vault, or .NET User Secrets (`dotnet user-secrets set "Twilio:AuthToken" "..."`).

### Step 4: Create SQL Server Database

```sql
CREATE DATABASE VoiceAgentDB;
```

> Tables (`customers`, `feedback_calls`, `feedbacks`, `orders`) are created automatically on first startup via `EnsureCreated()` in [Program.cs](VoiceAgent/Program.cs).

### Step 5: Expose Local Server (Development Only)

Twilio and Vapi webhooks need a public HTTPS URL. Start ngrok against the app's port:

```bash
ngrok http 5000
```

Copy the `https://xxxxx.ngrok.io` URL and:

1. Set it as `App:BaseUrl` in [appsettings.json](VoiceAgent/appsettings.json).
2. Update the Twilio webhook URLs (Step 3.1 → item 5) to use the new ngrok URL.
3. Update each Vapi assistant's *Server URL* (Step 3.3 → item 6) to use the new ngrok URL.

> **Tip:** ngrok URLs change every restart on the free tier. Use a reserved domain (`ngrok http --domain=your-name.ngrok-free.app 5000`) to avoid re-pasting the URL into Twilio/Vapi.

### Step 6: Run the Application

```bash
dotnet run
```

The server starts at `http://localhost:5000`.

- **Swagger UI**: http://localhost:5000/swagger
- **Health Check**: http://localhost:5000/health

---

## API Reference

### Customers

| Method | Endpoint | Description | Body |
|--------|----------|-------------|------|
| POST | `/api/customers` | Create customer | `{ "name", "phoneNumber", "email?", "company?" }` |
| GET | `/api/customers` | List all | Query: `?skip=0&limit=100` |
| GET | `/api/customers/{id}` | Get by ID | — |

### Outbound Calls (Feedback)

| Method | Endpoint | Description | Body |
|--------|----------|-------------|------|
| POST | `/api/calls/initiate` | Call one customer | `{ "customerId": 1 }` |
| POST | `/api/calls/initiate-bulk` | Call multiple | `{ "customerIds": [1, 2, 3] }` |
| GET | `/api/calls` | List all calls | Query: `?skip=0&limit=50` |
| GET | `/api/calls/{id}` | Get call status | — |

### Feedback

| Method | Endpoint | Description |
|--------|----------|-------------|
| GET | `/api/feedbacks` | List all feedback |
| GET | `/api/feedbacks/{id}` | Get specific feedback |
| GET | `/api/feedbacks/customer/{customerId}` | Feedback by customer |
| GET | `/api/feedbacks/stats/summary` | Aggregated statistics |

### Orders (Inbound)

| Method | Endpoint | Description | Body |
|--------|----------|-------------|------|
| GET | `/api/orders` | List orders | Query: `?status=pending` |
| GET | `/api/orders/{id}` | Get specific order | — |
| GET | `/api/orders/phone/{phoneNumber}` | Orders by phone | — |
| PATCH | `/api/orders/{id}/status` | Update status | `{ "status": "confirmed" }` |
| GET | `/api/orders/stats/summary` | Statistics + top items | — |

**Order statuses:** `pending` → `confirmed` → `processing` → `delivered`

### Vapi Voice Agent

| Method | Endpoint | Description | Body |
|--------|----------|-------------|------|
| POST | `/api/vapi/assistants/feedback` | Create feedback assistant in Vapi | — |
| POST | `/api/vapi/assistants/order` | Create order assistant in Vapi | — |
| POST | `/api/vapi/calls/feedback` | Outbound feedback call via Vapi | `{ "customerId": 1, "assistantId?": "..." }` |
| POST | `/api/vapi/calls/order` | Outbound order call via Vapi | `{ "customerId": 1, "assistantId?": "..." }` |
| GET | `/api/vapi/calls` | List recent Vapi calls | Query: `?limit=50` |
| GET | `/api/vapi/calls/{callId}` | Get Vapi call details | — |
| POST | `/api/vapi/webhook` | Vapi server webhook (receives function calls) | Auto-called by Vapi |

### Twilio Voice Webhooks (Internal — do not call directly)

| Endpoint | Purpose |
|----------|---------|
| `POST /api/voice/welcome` | Outbound: greeting + first question |
| `POST /api/voice/question/{n}` | Outbound: collect answers Q1-Q5 |
| `POST /api/voice/status` | Call status callback |
| `POST /api/inbound/answer` | Inbound: greeting + ask name |
| `POST /api/inbound/collect-name` | Inbound: record name |
| `POST /api/inbound/collect-item` | Inbound: record order item |
| `POST /api/inbound/more-items` | Inbound: ask for more items |
| `POST /api/inbound/ask-item` | Inbound: retry item prompt |
| `POST /api/inbound/confirm` | Inbound: confirm & save order |

---

## Database Schema

### customers
| Column | Type | Description |
|--------|------|-------------|
| Id | int (PK) | Auto-increment |
| Name | nvarchar(255) | Customer name |
| PhoneNumber | nvarchar(20) | Phone (E.164 format) |
| Email | nvarchar(255) | Optional |
| Company | nvarchar(255) | Optional |
| CreatedAt | datetime2 | Record creation time |

### feedback_calls
| Column | Type | Description |
|--------|------|-------------|
| Id | int (PK) | Auto-increment |
| CustomerId | int | FK to customers |
| CallSid | nvarchar(100) | Twilio Call SID |
| Status | nvarchar(50) | initiated/ringing/completed/failed |
| StartedAt | datetime2 | Call start time |
| EndedAt | datetime2 | Call end time |
| DurationSeconds | int | Call duration |

### feedbacks
| Column | Type | Description |
|--------|------|-------------|
| Id | int (PK) | Auto-increment |
| CallId | int | FK to feedback_calls |
| CustomerId | int | FK to customers |
| OverallSatisfaction | int | 1-5 rating |
| ProductQualityRating | int | 1-5 rating |
| ServiceRating | int | 1-5 rating |
| RecommendationScore | int | 1-10 NPS score |
| Comments | nvarchar(max) | Free text comments |
| Sentiment | nvarchar(50) | positive/neutral/negative |
| Transcript | nvarchar(max) | Full call transcript |
| CreatedAt | datetime2 | Record creation time |

### orders
| Column | Type | Description |
|--------|------|-------------|
| Id | int (PK) | Auto-increment |
| CustomerPhone | nvarchar(20) | Caller phone number |
| CustomerName | nvarchar(255) | Name given during call |
| CallSid | nvarchar(100) | Twilio Call SID |
| ItemName | nvarchar(255) | Ordered item |
| Quantity | int | Amount ordered |
| Unit | nvarchar(50) | kg/pieces/liters/boxes |
| Notes | nvarchar(max) | Special instructions |
| Status | nvarchar(50) | pending/confirmed/processing/delivered |
| Transcript | nvarchar(max) | Call transcript |
| CreatedAt | datetime2 | Order creation time |

---

## Deployment

### Option A: Azure App Service

```bash
# Publish
dotnet publish -c Release -o ./publish

# Deploy via Azure CLI
az webapp up --name voice-agent-dotnet --runtime "DOTNET|8.0" --os-type linux

# Set configuration (use App Settings, NOT appsettings.json in production)
az webapp config appsettings set --name voice-agent-dotnet --settings \
  "ConnectionStrings__DefaultConnection=Server=tcp:myserver.database.windows.net;Database=VoiceAgentDB;..." \
  "Twilio__AccountSid=ACxxx" \
  "Twilio__AuthToken=xxx" \
  "Twilio__PhoneNumber=+1234567890" \
  "OpenAI__ApiKey=sk-xxx" \
  "App__BaseUrl=https://voice-agent-dotnet.azurewebsites.net"
```

### Option B: Docker

Create `Dockerfile` in the project root:

```dockerfile
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY ["VoiceAgent.csproj", "."]
RUN dotnet restore
COPY . .
RUN dotnet publish -c Release -o /app/publish

FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "VoiceAgent.dll"]
```

```bash
docker build -t voice-agent-dotnet .
docker run -p 8080:8080 \
  -e "ConnectionStrings__DefaultConnection=Server=host.docker.internal;Database=VoiceAgentDB;User Id=sa;Password=xxx;TrustServerCertificate=True;" \
  -e "Twilio__AccountSid=ACxxx" \
  -e "Twilio__AuthToken=xxx" \
  -e "Twilio__PhoneNumber=+1234567890" \
  -e "OpenAI__ApiKey=sk-xxx" \
  -e "App__BaseUrl=https://yourdomain.com" \
  voice-agent-dotnet
```

### Option C: IIS (Windows Server)

1. Install [.NET 8 Hosting Bundle](https://dotnet.microsoft.com/download/dotnet/8.0)
2. Publish: `dotnet publish -c Release -o C:\inetpub\VoiceAgent`
3. Create IIS site pointing to publish folder
4. Set Application Pool to "No Managed Code"
5. Configure environment variables in `web.config` or Windows Environment Variables

### Option D: Azure Container Apps

```bash
az containerapp up --name voice-agent \
  --image voice-agent-dotnet:latest \
  --ingress external --target-port 8080
```

---

## Production Checklist

- [ ] Use environment variables or Azure Key Vault for secrets (never commit `appsettings.json` with real credentials)
- [ ] Set `App:BaseUrl` to your production HTTPS domain (Twilio requires HTTPS)
- [ ] Use Azure SQL or a dedicated SQL Server instance (not localhost)
- [ ] Update Twilio webhook URLs to production domain
- [ ] Enable Application Insights or Serilog for logging
- [ ] Add rate limiting to public endpoints
- [ ] Add authentication (API keys or JWT) for management endpoints
- [ ] Set `ASPNETCORE_ENVIRONMENT=Production`
- [ ] Configure CORS if calling from a frontend
- [ ] Set up health check monitoring on `/health`

---

## Usage Examples

```bash
# 1. Add a customer
curl -X POST http://localhost:5000/api/customers \
  -H "Content-Type: application/json" \
  -d "{\"name\": \"Rajesh Kumar\", \"phoneNumber\": \"+919876543210\", \"company\": \"TechCorp\"}"

# 2. Initiate a feedback call
curl -X POST http://localhost:5000/api/calls/initiate \
  -H "Content-Type: application/json" \
  -d "{\"customerId\": 1}"

# 3. Bulk feedback calls
curl -X POST http://localhost:5000/api/calls/initiate-bulk \
  -H "Content-Type: application/json" \
  -d "{\"customerIds\": [1, 2, 3]}"

# 4. View feedback statistics
curl http://localhost:5000/api/feedbacks/stats/summary

# 5. View pending orders (from inbound calls)
curl http://localhost:5000/api/orders?status=pending

# 6. Confirm an order
curl -X PATCH http://localhost:5000/api/orders/1/status \
  -H "Content-Type: application/json" \
  -d "{\"status\": \"confirmed\"}"

# 7. Get top ordered items
curl http://localhost:5000/api/orders/stats/summary
```

### Vapi Usage Examples

```bash
# 1. Create a feedback assistant (one-time setup)
curl -X POST http://localhost:5000/api/vapi/assistants/feedback
# Returns: { "assistantId": "asst_xxxx", "message": "..." }

# 2. Create an order assistant (one-time setup)
curl -X POST http://localhost:5000/api/vapi/assistants/order
# Returns: { "assistantId": "asst_yyyy", "message": "..." }

# 3. Initiate feedback call via Vapi (more natural conversation)
curl -X POST http://localhost:5000/api/vapi/calls/feedback \
  -H "Content-Type: application/json" \
  -d "{\"customerId\": 1, \"assistantId\": \"asst_xxxx\"}"

# 4. Initiate order call via Vapi
curl -X POST http://localhost:5000/api/vapi/calls/order \
  -H "Content-Type: application/json" \
  -d "{\"customerId\": 1, \"assistantId\": \"asst_yyyy\"}"

# 5. List Vapi calls
curl http://localhost:5000/api/vapi/calls

# 6. Get specific Vapi call details (transcript, duration, etc.)
curl http://localhost:5000/api/vapi/calls/{callId}
```

> Vapi setup (API key, phone number, assistants, webhook URL) is covered in **Setup → Step 3.3**.

---

## Feedback Questions (Outbound Call)

| # | Question | Scale |
|---|----------|-------|
| 1 | How satisfied are you with our product overall? | 1-5 |
| 2 | How would you rate the quality of our products? | 1-5 |
| 3 | How would you rate our customer service? | 1-5 |
| 4 | How likely are you to recommend us to others? | 1-10 (NPS) |
| 5 | Any additional comments or suggestions? | Free text |

---

## Troubleshooting

| Issue | Solution |
|-------|----------|
| `dotnet: command not found` | Install [.NET 8 SDK](https://dotnet.microsoft.com/download) |
| SQL connection failed | Check connection string, ensure SQL Server is running |
| Twilio webhooks not reaching server | Ensure ngrok is running, `BaseUrl` matches ngrok URL |
| OpenAI returns null | Check API key is valid, account has credits |
| Call connects but no audio | Verify TwiML URLs are accessible from internet |
| "No application encryption" warning | Add `TrustServerCertificate=True` to connection string |
