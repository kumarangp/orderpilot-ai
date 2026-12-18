import { useEffect, useRef, useState, type DragEvent, type FormEvent } from 'react'
import type { DocumentInfo, PolicyChunk } from '../api/types'
import { useApi } from '../hooks/useApi'

const SAMPLE_QUESTIONS = [
  'How long do customers have to return damaged goods?',
  'What is the credit limit for a new customer?',
  'When are backorders shipped?',
  'Which documents does a new supplier need?',
]

export default function DocumentsPage() {
  const docs = useApi<DocumentInfo[]>('/documents')
  const [uploading, setUploading] = useState(false)
  const [uploadError, setUploadError] = useState<string | null>(null)
  const [dragOver, setDragOver] = useState(false)
  const fileInput = useRef<HTMLInputElement>(null)

  // Poll every 2 s while any document is still being embedded; stop when all are done.
  const busy = docs.data?.some((d) => d.status === 'Queued' || d.status === 'Embedding') ?? false
  const { reload } = docs
  useEffect(() => {
    if (!busy) return
    const id = setInterval(reload, 2000)
    return () => clearInterval(id)
  }, [busy, reload])

  const upload = async (files: FileList | null) => {
    if (!files?.length) return
    setUploading(true)
    setUploadError(null)
    try {
      for (const file of Array.from(files)) {
        const form = new FormData()
        form.append('file', file)
        const res = await fetch('/api/documents', { method: 'POST', body: form })
        if (!res.ok) {
          let msg = `${file.name}: ${res.status} ${res.statusText}`
          try {
            const p = await res.json()
            msg = `${file.name}: ${p.detail ?? p.title ?? msg}`
          } catch {
            /* not JSON */
          }
          setUploadError(msg)
        }
      }
    } finally {
      setUploading(false)
      if (fileInput.current) fileInput.current.value = ''
      reload()
    }
  }

  const remove = async (d: DocumentInfo) => {
    await fetch(`/api/documents/${d.id}`, { method: 'DELETE' })
    reload()
  }

  const onDrop = (e: DragEvent<HTMLLabelElement>) => {
    e.preventDefault()
    setDragOver(false)
    void upload(e.dataTransfer.files)
  }

  return (
    <main>
      <h1>Documents</h1>
      <p className="sub">
        Policy documents the AI can search. Each file is split into chunks, turned into embeddings and stored in a
        SQL Server 2025 <code>VECTOR(768)</code> column.
      </p>

      <div className="docs-grid">
        <section>
          <label
            className={`dropzone${dragOver ? ' over' : ''}`}
            onDragOver={(e) => { e.preventDefault(); setDragOver(true) }}
            onDragLeave={() => setDragOver(false)}
            onDrop={onDrop}
          >
            <input ref={fileInput} id="doc-upload" type="file" accept=".pdf,.txt,.md" multiple hidden
              onChange={(e) => void upload(e.target.files)} />
            <b>{uploading ? 'Uploading…' : 'Drop PDF, .txt or .md files here'}</b>
            <span>or click to choose · max 10 MB · samples in <code>docs/sample-policies</code></span>
            <span className="pipeline">Extract → Chunk (800 chars) → Embed (Gemini) → VECTOR(768)</span>
          </label>
          {uploadError && <p className="error">{uploadError}</p>}

          <div className="card" style={{ marginTop: 16 }}>
            <h2 style={{ marginTop: 0 }}>Indexed documents</h2>
            {docs.error && <p className="error">{docs.error}</p>}
            {docs.data?.length === 0 && <p className="sub">No documents yet. Upload the four sample policies to start.</p>}
            {docs.data?.map((d) => (
              <div key={d.id} className="docrow">
                <div>
                  <b>{d.fileName}</b>
                  <span className="sub"> · {d.pageCount ?? '?'} pages · {d.chunkCount} chunks</span>
                  {(d.status === 'Queued' || d.status === 'Embedding') && (
                    <div className="progress">
                      <i style={{ width: `${d.chunkCount ? (d.embeddedCount / d.chunkCount) * 100 : 0}%` }} />
                    </div>
                  )}
                </div>
                <span className={`pill ${d.status === 'Indexed' ? 'ok' : d.status === 'Failed' ? 'failed' : 'checking'}`}>
                  {d.status === 'Embedding' ? `Embedding ${d.embeddedCount}/${d.chunkCount}` : d.status}
                </span>
                <button type="button" className="ghost small" onClick={() => void remove(d)}>Delete</button>
              </div>
            ))}
          </div>
        </section>

        <SearchPreview />
      </div>
    </main>
  )
}

// Shows exactly what the AI's search_policies tool would retrieve for a question.
function SearchPreview() {
  const [question, setQuestion] = useState(SAMPLE_QUESTIONS[0])
  const [path, setPath] = useState<string | null>(null)
  const result = useApi<PolicyChunk[]>(path)

  const run = (q: string, e?: FormEvent) => {
    e?.preventDefault()
    setQuestion(q)
    const next = `/documents/search?q=${encodeURIComponent(q.trim())}&top=4`
    if (next === path) result.reload()
    else setPath(next)
  }

  return (
    <section className="card">
      <h2 style={{ marginTop: 0 }}>Retrieval preview</h2>
      <p className="sub">What the AI's <code>search_policies</code> tool finds. Smaller distance = closer meaning.</p>
      <form className="toolform" onSubmit={(e) => run(question, e)}>
        <label style={{ flex: 1 }}>
          <span>Question</span>
          <input id="rag-question" value={question} onChange={(e) => setQuestion(e.target.value)} />
        </label>
        <button type="submit" disabled={result.loading}>{result.loading ? 'Searching…' : 'Search'}</button>
      </form>
      <div className="chips">
        {SAMPLE_QUESTIONS.map((q) => (
          <button key={q} type="button" className="ghost small" onClick={() => run(q)}>{q}</button>
        ))}
      </div>
      {result.ms !== null && !result.loading && <p className="reqline">{result.ms} ms (embedding the question + vector search)</p>}
      {result.error && <p className="error">{result.error}</p>}
      {result.data?.length === 0 && <p className="sub">No embedded chunks yet.</p>}
      {result.data?.map((c, i) => (
        <div key={c.chunkId} className="hit">
          <div className="hit-head">
            <b>{i + 1}. {c.citation}</b>
            <span className="dist">
              distance {c.distance.toFixed(3)}
              <i style={{ width: `${Math.max(4, (1 - Math.min(c.distance, 1)) * 100)}%` }} />
            </span>
          </div>
          <p>{c.content}</p>
        </div>
      ))}
    </section>
  )
}
