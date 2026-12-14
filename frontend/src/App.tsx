import { useEffect, useRef, useState } from 'react'
type Status = 'Todo' | 'InProgress' | 'Done'
type Task = { id: string; title: string; status: Status }
type Board = { id: string; name: string; tasks: Task[] }
const columns: { status: Status; label: string; description: string }[] = [
  { status: 'Todo', label: 'To do', description: 'Planned work' },
  { status: 'InProgress', label: 'In progress', description: 'Work in motion' },
  { status: 'Done', label: 'Done', description: 'Completed tasks' }
]
const transitions: Record<Status, Status[]> = {
  Todo: ['InProgress'], InProgress: ['Todo', 'Done'], Done: ['InProgress']
}

// A failed/timed-out POST keeps the SAME key for the next retry; a successful POST clears it.
const pendingKeys = new Map<string, string>()
type BoardPage = { items: Board[]; page: number; pageSize: number; hasMore: boolean }
async function api(path: string, method = 'GET', payload?: unknown) {
  const retryIdentity = method === 'POST' ? path + ':' + JSON.stringify(payload) : ''
  if (retryIdentity && !pendingKeys.has(retryIdentity)) pendingKeys.set(retryIdentity, crypto.randomUUID())
  // AbortSignal bounds HTTP hangs; finally always re-enables controls after failure.
  const signal = AbortSignal.timeout(10000)
  let response: Response
  try {
    response = await fetch('/api' + path, {
      method, signal, headers: {
        ...(payload ? { 'Content-Type': 'application/json' } : {}),
        ...(retryIdentity ? { 'Idempotency-Key': pendingKeys.get(retryIdentity)! } : {})
      },
      body: payload ? JSON.stringify(payload) : undefined
    })
  } catch (error) {
    if (signal.aborted) throw new Error('Request timed out. You can safely retry.')
    throw error
  }
  if (!response.ok) {
    const info = await response.json().catch(() => ({}))
    throw new Error(info.detail || info.title || info.error || 'Request failed (' + response.status + ')')
  }
  if (retryIdentity) pendingKeys.delete(retryIdentity)
  return response.status === 204 ? null : response.json()
}

export default function App() {
  const [boards, setBoards] = useState<Board[]>([])
  const [page, setPage] = useState(1)
  const [hasMore, setHasMore] = useState(false)
  const [editTaskId, setEditTaskId] = useState('')
  const [editTitle, setEditTitle] = useState('')
  const requestSequence = useRef(0)
  const [selectedId, setSelectedId] = useState('')
  const [title, setTitle] = useState('')
  const [boardName, setBoardName] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const board = boards.find(b => b.id === selectedId) ?? boards[0]

  async function refresh(preferredId?: string, targetPage = page) {
    const request = ++requestSequence.current
    const result = await api('/boards?page=' + targetPage + '&pageSize=20') as BoardPage
    // Older GET results must never overwrite newer task/board mutations.
    if (request !== requestSequence.current) return
    let items = result.items
    if (preferredId && !items.some(b => b.id === preferredId)) {
      const selected = await api('/boards/' + preferredId) as Board
      if (request !== requestSequence.current) return
      items = [selected, ...items]
    }
    setBoards(items)
    setPage(targetPage)
    setHasMore(result.hasMore)
    setSelectedId(previous => preferredId ?? (items.some(b => b.id === previous) ? previous : (items[0]?.id ?? '')))
  }
  useEffect(() => { refresh(undefined, 1).catch(e => setError(e.message)) }, [])

  async function execute(action: () => Promise<unknown>, id?: string | (() => string | undefined), afterSuccess?: () => void) {
    setBusy(true); setError('')
    // Cancel logically (ignore result) from any in-flight older GET before mutation.
    ++requestSequence.current
    try {
      await action()
      afterSuccess?.()
      await refresh(typeof id === 'function' ? id() : id)
    } catch (e) { setError(e instanceof Error ? e.message : String(e)) }
    finally { setBusy(false) }
  }

  return <div className="shell">
    <aside className="sidebar">
      <div className="brand"><span className="brand-icon">K</span><div><strong>Kanban Lab</strong><small>.NET Foundations</small></div></div>
      <div className="side-heading">WORKSPACE</div>
      <div className="nav-item active">▦ <span>My boards</span><span className="nav-count">{boards.length}</span></div>
      <div className="side-heading gap-top">BOARDS</div>
      {boards.map(b => <button key={b.id} onClick={() => setSelectedId(b.id)} className={'board-link ' + (board?.id === b.id ? 'selected' : '')}><span className="board-dot"/> {b.name}</button>)}
      <form className="create-board" onSubmit={e => {
        e.preventDefault(); if (!boardName.trim()) return
        const name = boardName
        let createdId = ''
        execute(async () => {
          const result = await api('/boards', 'POST', { name })
          createdId = result.id
        }, () => createdId, () => setBoardName(''))
      }}>
        <input value={boardName} onChange={e => setBoardName(e.target.value)} placeholder="New board name" maxLength={80} aria-label="New board name"/>
        <button disabled={busy || !boardName.trim()} type="submit">+ Create board</button>
      </form>
      <div className="page-controls"><button disabled={busy || page === 1} onClick={() => refresh(undefined, page - 1).catch(e => setError(e.message))}>← Prev</button><span>Page {page}</span><button disabled={busy || !hasMore} onClick={() => refresh(undefined, page + 1).catch(e => setError(e.message))}>Next →</button></div>
      <div className="sidebar-foot"><div className="online-dot"/> Learning workspace <small>ASP.NET Core · EF Core · SQLite</small></div>
    </aside>

    <main className="main">
      <header className="topbar"><span>Workspace <b>/</b> Boards <b>/</b> <strong>{board?.name ?? 'Kanban'}</strong></span><span className="env">● LOCAL DEMO</span></header>
      <section className="content">
        <div className="eyebrow">PROJECT BOARD <span className="dot-separator">•</span> BACKEND LEARNING</div>
        <div className="heading-row"><div><h1>{board?.name ?? 'Your Kanban workspace'}</h1><p>Manage tasks while exploring .NET backend architecture and domain rules.</p></div><div className="avatars"><span>BE</span><span>FE</span></div></div>
        <div className="metrics"><div><span>Total tasks</span><strong>{board?.tasks.length ?? 0}</strong></div><div><span>In progress</span><strong>{board?.tasks.filter(t => t.status === 'InProgress').length ?? 0}</strong></div><div><span>Completed</span><strong>{board?.tasks.filter(t => t.status === 'Done').length ?? 0}</strong></div><div><span>Completion</span><strong>{board?.tasks.length ? Math.round(100 * board.tasks.filter(t => t.status === 'Done').length / board.tasks.length) : 0}%</strong></div></div>
        <div className="toolbar"><div><strong>Board view</strong><span>Drag-free transitions enforce Domain business rules</span></div><form onSubmit={e => {
          e.preventDefault(); if (!board || !title.trim()) return
          const draft = title
          execute(() => api('/boards/' + board.id + '/tasks','POST',{title: draft}), board.id, () => setTitle(''))
        }}><input value={title} onChange={e => setTitle(e.target.value)} placeholder="What needs to be done?" maxLength={120} aria-label="New task"/><button disabled={!board || busy || !title.trim()}>+ Add task</button></form></div>
        {error && <div className="error" role="alert">{error} <button onClick={() => setError('')}>Dismiss</button></div>}
        <div className="columns">{columns.map(c => <section className="column" key={c.status}>
          <div className="column-title"><div><span className={'status-indicator ' + c.status}/><strong>{c.label}</strong><span className="count">{board?.tasks.filter(t => t.status === c.status).length ?? 0}</span></div><span>•••</span></div>
          <div className="column-description">{c.description}</div>
          {board?.tasks.filter(t => t.status === c.status).map((task, i) => <article className="task" key={task.id}>
            <div className="task-id">TASK-{String(i + 1).padStart(3,'0')} <span>•••</span></div>
            {editTaskId === task.id ? <form className="edit-form" onSubmit={e => {
              e.preventDefault(); if (!editTitle.trim()) return
              execute(() => api('/tasks/' + task.id + '/title', 'PATCH', { title: editTitle }), board.id, () => setEditTaskId(''))
            }}><input aria-label="Rename task" value={editTitle} maxLength={120} onChange={e => setEditTitle(e.target.value)}/><button disabled={busy || !editTitle.trim()}>Save</button><button type="button" onClick={() => setEditTaskId('')}>Cancel</button></form>
              : <h3>{task.title}</h3>}
            <span className={'pill ' + task.status}>{c.label}</span>
            <div className="task-actions"><button disabled={busy} onClick={() => { setEditTaskId(task.id); setEditTitle(task.title) }}>✎ Rename</button>{transitions[task.status].map(next => <button key={next} disabled={busy} onClick={() => execute(() => api('/tasks/' + task.id + '/status','PATCH',{status: next}), board.id)}>{next === 'Done' ? '✓ Complete' : next === 'Todo' ? '← To do' : '→ In progress'}</button>)}</div>
          </article>)}
          {!board?.tasks.some(t => t.status === c.status) && <div className="empty">No tasks yet</div>}
        </section>)}</div>
        <footer>Built for learning · React 19 frontend · .NET 10 backend · Clean Architecture</footer>
      </section>
    </main>
  </div>
}