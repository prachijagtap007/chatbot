import React from 'react'
import { createRoot } from 'react-dom/client'
import { Provider } from 'react-redux'
import { loadMode, store } from './chat'
import App from './App'

store.dispatch(loadMode())

createRoot(document.getElementById('root')).render(
  <Provider store={store}>
    <App />
  </Provider>
)
