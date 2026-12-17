import { configureStore, createAsyncThunk, createSlice } from '@reduxjs/toolkit'
import { loadHistory } from './history'

export const loadMode = createAsyncThunk('chat/loadMode', async () => {
  const response = await fetch('/api/status')
  if (!response.ok) throw new Error('Offline')
  return (await response.json()).mode
})

export const sendMessage = createAsyncThunk(
  'chat/send',
  async (text, { getState }) => {
    // The API accepts seven previous exchanges plus the new question.
    const messages = getState().messages.slice(-14).map(({ role, content }) => ({
      role,
      content: content.slice(0, 8000),
    }))
    messages.push({ role: 'user', content: text })

    const response = await fetch('/api/chat', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ messages }),
    })
    const data = await response.json()
    if (!response.ok || typeof data.reply !== 'string') {
      throw new Error(data.error || 'Please try again.')
    }
    return data.reply
  },
  { condition: (text, { getState }) => Boolean(text.trim() && !getState().pending) }
)

const chat = createSlice({
  name: 'chat',
  initialState: {
    mode: 'Connecting...',
    messages: loadHistory(),
    pending: '',
    error: '',
  },
  reducers: {
    clearChat(state) {
      state.messages = []
      state.error = ''
    },
  },
  extraReducers: builder => {
    builder
      .addCase(loadMode.fulfilled, (state, action) => {
        state.mode = action.payload
      })
      .addCase(loadMode.rejected, state => {
        state.mode = 'Offline'
      })
      .addCase(sendMessage.pending, (state, action) => {
        state.pending = action.meta.arg
        state.error = ''
      })
      .addCase(sendMessage.fulfilled, (state, action) => {
        state.messages.push(
          { role: 'user', content: state.pending },
          { role: 'assistant', content: action.payload }
        )
        state.pending = ''
      })
      .addCase(sendMessage.rejected, (state, action) => {
        state.pending = ''
        state.error = action.error.message
      })
  },
})

export const { clearChat } = chat.actions
export const store = configureStore({ reducer: chat.reducer })
