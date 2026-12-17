const key = 'orbit'

export function loadHistory() {
  try {
    const items = JSON.parse(localStorage.getItem(key))
    if (!Array.isArray(items) || items.length % 2) return []

    const valid = items.every((item, index) =>
      typeof item?.content === 'string' &&
      item.role === (index % 2 ? 'assistant' : 'user')
    )
    return valid ? items : []
  } catch {
    return []
  }
}

export function saveHistory(messages) {
  try {
    if (messages.length) localStorage.setItem(key, JSON.stringify(messages))
    else localStorage.removeItem(key)
    return true
  } catch {
    return false
  }
}
