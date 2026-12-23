// 统一 API 封装：自动带 Token（Cookie 之外的备用通道）与 JSON 处理
const TOKEN_KEY = 'haonav_token'

export function getToken() { return localStorage.getItem(TOKEN_KEY) || '' }
export function setToken(t) { t ? localStorage.setItem(TOKEN_KEY, t) : localStorage.removeItem(TOKEN_KEY) }

/** 探测登录态（不触发 401 刷新循环），返回 { token, username } 或 null */
export async function probeAdmin() {
  try {
    const res = await fetch('/api/admin/token', {
      headers: { 'X-HaoNav-Token': getToken() },
      credentials: 'same-origin',
    })
    const json = await res.json()
    if (json.code === 0 && json.data?.token) {
      setToken(json.data.token)
      return { token: json.data.token, username: json.data.username || 'admin' }
    }
    return null
  } catch {
    return null
  }
}

async function request(method, url, body) {
  const headers = { 'X-HaoNav-Token': getToken() }
  let payload = undefined
  if (body !== undefined && !(body instanceof FormData)) {
    headers['Content-Type'] = 'application/json'
    payload = JSON.stringify(body)
  } else if (body instanceof FormData) {
    payload = body
  }
  const res = await fetch(url, { method, headers, body: payload, credentials: 'same-origin' })
  const text = await res.text()
  let json
  try { json = JSON.parse(text) } catch { throw new Error(`HTTP ${res.status}`) }
  if (json.code === 401) {
    const hadToken = !!getToken()
    setToken('')
    if (hadToken) location.reload()
    throw new Error(json.msg || '未授权')
  }
  if (json.code !== 0) throw new Error(json.msg || '请求失败')
  return json.data
}

export const api = {
  get: (url) => request('GET', url),
  post: (url, body) => request('POST', url, body),
  put: (url, body) => request('PUT', url, body),
  del: (url) => request('DELETE', url),
}
