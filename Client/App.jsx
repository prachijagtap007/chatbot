import React, { useEffect, useRef, useState } from 'react'
import { useDispatch, useSelector } from 'react-redux'
import { clearChat, sendMessage } from './chat'
import { saveHistory } from './history'

const prompts = ['Summarize the file', 'What are the key points?', 'List the main topics']

function Logo({ size }) {
  return (
    <svg aria-hidden="true" width={size} height={size} viewBox="0 0 64 64">
      <g fill="none" stroke="currentColor" strokeWidth="4" transform="rotate(-32 32 32)">
        <circle cx="32" cy="32" r="21" />
        <ellipse cx="32" cy="32" rx="31" ry="9" />
        <circle cx="56" cy="26" r="4" fill="currentColor" />
      </g>
    </svg>
  )
}

function Conversation({ messages, pending, onSend }) {
  const panel = useRef(null)

  useEffect(() => {
    panel.current.scrollTop = panel.current.scrollHeight
  }, [messages, pending])

  return (
    <main ref={panel}>
      {!messages.length && !pending && (
        <section>
          <Logo size={80} />
          <h1>Ask about your document</h1>
          <nav aria-label="Try a prompt">
            {prompts.map(prompt => (
              <button key={prompt} onClick={() => onSend(prompt)}>{prompt}</button>
            ))}
          </nav>
        </section>
      )}
      <div role="log">
        {messages.map(({ role, content }, index) => (
          <article key={index}>
            {role === 'assistant' && <b>Orbit</b>}
            <div className={role}>{content}</div>
          </article>
        ))}
        {pending && <article><div className="user">{pending}</div></article>}
      </div>
    </main>
  )
}

function Composer({ draft, setDraft, busy, onSend }) {
  const input = useRef(null)

  useEffect(() => {
    const field = input.current
    field.style.height = 'auto'
    field.style.height = field.scrollHeight + 'px'
  }, [draft])

  useEffect(() => {
    if (!busy) input.current.focus()
  }, [busy])

  function handleKeyDown(event) {
    if (event.key !== 'Enter' || event.shiftKey || event.nativeEvent.isComposing) return
    event.preventDefault()
    event.currentTarget.form.requestSubmit()
  }

  return (
    <form onSubmit={event => {
      event.preventDefault()
      onSend(draft)
    }}>
      <textarea
        ref={input}
        aria-label="Message"
        placeholder="Message Orbit..."
        rows={1}
        maxLength={2000}
        readOnly={busy}
        value={draft}
        onChange={event => setDraft(event.target.value)}
        onKeyDown={handleKeyDown}
      />
      <button disabled={busy || !draft.trim()} aria-label="Send message">&uarr;</button>
    </form>
  )
}

export default function App() {
  const dispatch = useDispatch()
  const messages = useSelector(state => state.messages)
  const pending = useSelector(state => state.pending)
  const mode = useSelector(state => state.mode)
  const error = useSelector(state => state.error)
  const [draft, setDraft] = useState('')
  const [saved, setSaved] = useState(true)
  const previous = useRef(messages)
  const busy = Boolean(pending)

  useEffect(() => {
    if (messages !== previous.current) {
      setSaved(saveHistory(messages))
      previous.current = messages
    }
  }, [messages])

  async function send(text) {
    if (busy || !text.trim()) return
    setDraft('')
    const action = await dispatch(sendMessage(text.trim()))
    if (sendMessage.rejected.match(action)) setDraft(text)
  }

  function reset() {
    setDraft('')
    dispatch(clearChat())
  }

  return (
    <>
      <header>
        <Logo size={34} />
        <strong>Orbit</strong>
        <small>{mode}</small>
        <button disabled={busy} onClick={reset}>+ New chat</button>
      </header>
      <Conversation messages={messages} pending={pending} onSend={send} />
      <footer>
        <small role="status">{busy ? 'Orbit is thinking...' : error}</small>
        <Composer draft={draft} setDraft={setDraft} busy={busy} onSend={send} />
        <small>
          {saved ? 'Saved in this browser. New chat clears history.' : 'Could not update browser history.'}
        </small>
      </footer>
    </>
  )
}

