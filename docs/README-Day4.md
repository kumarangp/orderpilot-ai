# OrderPilot AI: Day 4, RAG over policy documents

**Goal:** upload policy documents. OrderPilot stores them as vectors in SQL Server 2025, and the AI
answers policy questions **with citations**, combining them with order data when needed.

## How it works

```
UPLOAD (fast, in the request)                     BACKGROUND (EmbeddingWorker)
PDF ─▶ FileTextExtractor ─▶ TextChunker ─▶ ai.DocumentChunks ──queue──▶ Gemini embeddings ─▶ VECTOR(768) column
       (PdfPig, per page)   (800 chars,      (text, no vector yet)         (batches of 16)     status: Indexed
                             150 overlap)

ASK
"Can the customer of order 73420 return it?"
  ─▶ get_order_details(73420)                    ─▶ order + dates from WideWorldImporters (EF Core)
  ─▶ search_policies("return window")            ─▶ embed question ─▶ VECTOR_DISTANCE('cosine') ─▶ top 4 chunks
  ─▶ answer citing [Returns Policy.pdf p.1]
```

## What was added

| Layer | File | What it does |
|---|---|---|
| Core | `Models/DocumentModels.cs` | `DocumentInfo`, `TextChunk`, `PolicyChunk` (with `Citation`) |
| Core | `Rag/RagContracts.cs` | Interfaces: extractor, chunker, store, service, queue |
| Core | `Rag/TextChunker.cs` | Paragraph-aware chunks per page, with overlap (Transient) |
| Core | `Rag/EmbeddingMath.cs` | Fit 3072-dim embeddings to 768 and normalise; vector → JSON |
| API | `Rag/FileTextExtractor.cs` | PDF (PdfPig) and .txt/.md text, one entry per page (Transient) |
| API | `Rag/DocumentStore.cs` | Dapper + `VECTOR(768)` insert and `VECTOR_DISTANCE` search |
| API | `Rag/EmbeddingQueue.cs`, `EmbeddingWorker.cs` | `Channel<int>` queue + `BackgroundService`; re-queues unfinished work after restart |
| API | `Rag/DocumentService.cs` | Upload validation, question-embedding cache, search |
| API | `Controllers/DocumentsController.cs` | `POST/GET/DELETE /api/documents`, `GET /api/documents/search` |
| API | `Ai/OrderTools.cs` | 7th tool: `search_policies` |
| API | `Ai/ChatService.cs` | Prompt rules: cite sources, combine data + policy |
| Docs | `docs/sample-policies/*.pdf` | 4 fictional policies (+ the script that made them) |
| Tests | `RagTests.cs`, `OrderToolsTests.cs` | Chunker, embedding maths, the new tool |
| React | `pages/DocumentsPage.tsx` | Upload (drag and drop), embedding progress, retrieval preview |

---

## Steps

### 1. Stop the API (Ctrl + C), then add the PDF library
```bash
cd /d/Projects/OrderPilot
dotnet add src/OrderPilot.Api/OrderPilot.Api.csproj package UglyToad.PdfPig
```

### 2. Build and test
```bash
dotnet build OrderPilot.slnx
dotnet test OrderPilot.slnx          # expect 38 passed
```

### 3. Run (two terminals)
```bash
dotnet run --project src/OrderPilot.Api --launch-profile http
cd web && npm run dev
```

### 4. Upload the sample policies
Open **http://localhost:5173/documents**. Drag the four PDFs from `docs/sample-policies` onto the drop zone.
Each one goes **Queued → Embedding n/N → Indexed** within a few seconds.

---

## Test checklist

**Documents page**
- [ ] All 4 PDFs reach **Indexed** (2 pages each)
- [ ] Retrieval preview: *How long do customers have to return damaged goods?* → top hit **Returns Policy.pdf**, text about 60 days
- [ ] *What is the credit limit for a new customer?* → **Customer Credit Terms.pdf**, $5,000
- [ ] Ask the same question twice: the second is faster (question embedding cached)
- [ ] Upload a `.docx` → *"Only .pdf, .txt and .md files are supported."*
- [ ] Delete a document → it disappears; its chunks go too (cascade delete)

**Chat (Ask OrderPilot)**
- [ ] *How long do customers have to return damaged goods?* → tool chip `search_policies`, answer *60 days with photos* and a citation like **[Returns Policy.pdf p.1]**
- [ ] *Is there a restocking fee?* → 15% for change-of-mind returns over $1,000
- [ ] *What happens if an invoice is 70 days overdue?* → account on hold, interest 1.5%/month
- [ ] **Data + policy together:** *Can the customer of order 73420 still return it?* → `get_order_details` **and** `search_policies`, reasoning with dates
- [ ] **Not in the documents:** *What is our holiday leave policy?* → says the documents don't cover it

**Behind the scenes**
- [ ] SSMS: `SELECT d.FileName, COUNT(*) FROM OrderPilot.ai.DocumentChunks c JOIN OrderPilot.ai.Documents d ON d.Id = c.DocumentId GROUP BY d.FileName;`
- [ ] API terminal: *"Embedding document N: X chunks"*, then *"Document N indexed"*
- [ ] Restart the API while a document is embedding → it finishes after the restart

### 5. Commit
```bash
git add . && git commit -m "Day 4: RAG over policy documents with SQL Server 2025 vector search" && git push
```
Docker: `docker compose up -d --build api web`, then upload the PDFs again at http://localhost:3000/documents (Docker has its own database).

---

## If something goes wrong

| Symptom | Likely cause / fix |
|---|---|
| Status **Failed** | Embedding call failed. The API terminal shows why: wrong `Ai:EmbeddingModel`, 429 quota, or a network error. Delete the document and upload again. |
| *Embedding has N dimensions; at least 768 are needed* | The embedding model returns small vectors. Use `gemini-embedding-001`. |
| SQL error mentioning **VECTOR** | Must be SQL Server 2025. Check the `ai.DocumentChunks` table from `02_create_orderpilot_db.sql`. |
| *No text found* | The PDF is a scanned image. RAG needs a text layer (or OCR, out of scope). |
| The chat answers without `search_policies` | Ask with policy words (*policy, return, credit terms*); the tool description tells the model when to use it. |

---

## Interview notes: concepts used today

| Concept | Where | One-line answer |
|---|---|---|
| **RAG** | Whole feature | Retrieve relevant passages, then let the model answer only from them, with citations. Cheaper and fresher than fine-tuning. |
| **Embeddings** | `IEmbeddingGenerator`, Gemini embedding model | A vector that represents meaning; similar meaning = small cosine distance. |
| **Chunking with overlap** | `TextChunker` | Small enough to be precise and cheap; overlap keeps sentences cut at a boundary whole; never across pages, so citations are exact. |
| **Matryoshka truncation** | `EmbeddingMath.FitTo` | gemini-embedding-001 front-loads meaning: keep the first 768 of 3072 numbers and re-normalise. 4× less storage. |
| **Vector database in SQL Server 2025** | `VECTOR(768)`, `VECTOR_DISTANCE('cosine', …)` | No extra vector DB; vectors live next to the relational data with the same backups and security. |
| **Exact vs approximate search** | `DocumentStore.SearchAsync` | Exact (k-NN) is instant for hundreds of chunks; millions would need a vector index (ANN). |
| **Provider-specific SQL** | Dapper for vectors, EF Core for orders | Use the ORM where it fits; drop to SQL for engine-specific features. |
| **BackgroundService + Channel<T>** | `EmbeddingWorker`, `EmbeddingQueue` | Upload returns immediately; slow AI work runs in the background. |
| **Scoped from Singleton** | `IServiceScopeFactory.CreateScope()` in the worker | Avoids the captive dependency: a fresh scope per document. |
| **Resilience** | Re-queue on startup, status Failed, small pause between batches | Survives restarts and free-tier rate limits. |
| **Caching AI calls** | Question embeddings in `IMemoryCache` | The same question doesn't cost a second API call. |
| **Grounded answers with citations** | Prompt rule + `Citation` property | Every policy fact points to file and page; says "not covered" instead of guessing. |
| **Multi-tool reasoning** | Order data + policy in one answer | The model plans: fetch the order, fetch the rule, compare dates. |
| **All three DI lifetimes again** | Extractor/Chunker Transient, Store/Service Scoped, Queue/Embedder Singleton, Worker hosted | Each lifetime matches how long the object's state should live. |
| **File upload safety** | Size limit, extension check, `Path.GetFileName`, chunk limit | Rejects oversized, unsupported or path-traversal names before any processing. |
| **React polling** | `useEffect` + `setInterval` only while busy, cleanup on change | Stops polling automatically when everything is indexed. |
| **Drag and drop + FormData** | `DocumentsPage` | Multipart upload without extra libraries. |

**Next, Day 5:** a buffer day to finish and polish Days 1-4, add the Traditional way screen (manual order entry vs AI), and start the MCP server.
