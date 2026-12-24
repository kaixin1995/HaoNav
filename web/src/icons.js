// 智能图标与名称徽标生成工具（同源服务端磁盘缓存 + 浏览器 localStorage 负缓存）：
// 1. 内网/回环/私网 IP 直接跳过外部与接口请求，0ms 生成彩色名称徽标
// 2. 公网域名统一走同源缓存代理 /api/icon/{host}（服务端持久化 30 天，浏览器强缓存 7 天）
// 3. 任何获取不到的图标，浏览器自动写入 7 天 localStorage 负缓存，二次访问 0 请求直接显示名称徽标

const MISS_KEY = 'haonav_icon_miss_v1'
const MISS_TTL_MS = 7 * 24 * 3600 * 1000

const GRADIENTS = [
  'linear-gradient(135deg, #3b82f6, #2563eb)', // 经典蓝
  'linear-gradient(135deg, #10b981, #059669)', // 翡翠绿
  'linear-gradient(135deg, #8b5cf6, #6d28d9)', // 极光紫
  'linear-gradient(135deg, #f97316, #ea580c)', // 活力橙
  'linear-gradient(135deg, #ec4899, #db2777)', // 玫瑰粉
  'linear-gradient(135deg, #06b6d4, #0284c7)', // 晴空青
  'linear-gradient(135deg, #f59e0b, #d97706)', // 琥珀金
  'linear-gradient(135deg, #6366f1, #4f46e5)', // 靛青蓝
  'linear-gradient(135deg, #14b8a6, #0d9488)', // 薄荷青
  'linear-gradient(135deg, #ef4444, #dc2626)', // 珊瑚红
  'linear-gradient(135deg, #a855f7, #7c3aed)', // 薰衣紫
  'linear-gradient(135deg, #0ea5e9, #2563eb)', // 蔚海蓝
]

// 懒加载内存 + localStorage 失败缓存（防重复请求 204/404 图标）
let missMap = null
let saveTimer = null

function loadMissMap() {
  if (missMap) return missMap
  missMap = Object.create(null)
  try {
    const raw = localStorage.getItem(MISS_KEY)
    if (raw) {
      const parsed = JSON.parse(raw)
      const now = Date.now()
      for (const [k, exp] of Object.entries(parsed)) {
        if (typeof exp === 'number' && exp > now) missMap[k] = exp
      }
    }
  } catch {}
  return missMap
}

export function markIconMiss(key) {
  if (!key) return
  const map = loadMissMap()
  map[key] = Date.now() + MISS_TTL_MS
  if (saveTimer) clearTimeout(saveTimer)
  saveTimer = setTimeout(() => {
    try {
      const keys = Object.keys(map)
      if (keys.length > 600) {
        // 超限时裁剪最早的条目
        keys.slice(0, keys.length - 500).forEach((k) => delete map[k])
      }
      localStorage.setItem(MISS_KEY, JSON.stringify(map))
    } catch {}
  }, 500)
}

function isIconMissed(key) {
  if (!key) return false
  const exp = loadMissMap()[key]
  return typeof exp === 'number' && exp > Date.now()
}

export function extractHost(url) {
  try { return new URL(url).hostname.toLowerCase() } catch { return '' }
}

/** 判断是否为内网 / 本机 / 私有地址 */
export function isIntranetHost(host) {
  if (!host) return true
  const h = host.replace(/^\[|\]$/g, '').toLowerCase()
  if (h === 'localhost' || h.endsWith('.local') || h.endsWith('.lan') || h.endsWith('.internal') || h.endsWith('.home')) return true
  if (h.includes(':')) {
    return h === '::1' || h.startsWith('fc') || h.startsWith('fd') || h.startsWith('fe80')
  }
  const m = h.match(/^(\d{1,3})\.(\d{1,3})\.(\d{1,3})\.(\d{1,3})$/)
  if (m) {
    const [a, b] = [Number(m[1]), Number(m[2])]
    if (a === 10 || a === 127 || a === 0) return true
    if (a === 192 && b === 168) return true
    if (a === 172 && b >= 16 && b <= 31) return true
    if (a === 169 && b === 254) return true
    if (a === 100 && b >= 64 && b <= 127) return true
    return false
  }
  return !h.includes('.')
}

export function isIntranetUrl(url) {
  return isIntranetHost(extractHost(url))
}

/** 获取图标的缓存键（用于记录失败负缓存） */
export function iconCacheKey(link) {
  if (link.iconurl && link.iconurl.trim()) return 'u:' + link.iconurl.trim()
  const host = extractHost(link.url)
  return host ? 'h:' + host : ''
}

/** 解析最终图片地址：公网走同源服务端持久化缓存 /api/icon/{host}；内网或已知失败返回空串直接显示文字徽标 */
export function resolveFaviconUrl(link) {
  const key = iconCacheKey(link)
  if (key && isIconMissed(key)) return ''
  if (link.iconurl && link.iconurl.trim()) return link.iconurl.trim()
  const host = extractHost(link.url)
  if (!host || isIntranetHost(host)) return ''
  return `/api/icon/${encodeURIComponent(host)}`
}

/** 根据书签名称智能提取 1~2 位高辨识度徽标字 */
export function monogramText(title, fallbackUrl = '') {
  const raw = (title || '').trim().replace(/^[\s\-_•·【\[（(]+/, '')
  const text = raw || extractHost(fallbackUrl) || '?'
  if (/^[\u4e00-\u9fff\u3040-\u30ff\uac00-\ud7af]/.test(text)) {
    return text.slice(0, 1)
  }
  const clean = text.replace(/[^a-zA-Z0-9\s\-_.]/g, ' ').trim()
  if (clean) {
    const parts = clean.split(/[\s\-_.]+/).filter(Boolean)
    if (parts.length >= 2) {
      return (parts[0][0] + parts[1][0]).toUpperCase()
    }
    const camel = clean.match(/[A-Z][a-z0-9]*/g)
    if (camel && camel.length >= 2) {
      return (camel[0][0] + camel[1][0]).toUpperCase()
    }
    return clean.slice(0, 2).toUpperCase()
  }
  return text.slice(0, 1).toUpperCase()
}

/** 根据书签名称确定性生成和谐渐变背景色 */
export function monogramStyle(title, fallbackUrl = '') {
  const s = (title || fallbackUrl || 'HaoNav').trim()
  let hash = 0
  for (let i = 0; i < s.length; i++) {
    hash = ((hash << 5) - hash + s.charCodeAt(i)) | 0
  }
  const idx = Math.abs(hash) % GRADIENTS.length
  return { background: GRADIENTS[idx] }
}
