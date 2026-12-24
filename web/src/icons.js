// 智能图标与名称徽标生成工具（同源服务端磁盘缓存 + 浏览器 localStorage 负缓存）：
// 1. 内网/回环/私网 IP 直接跳过外部与接口请求，0ms 生成彩色名称徽标
// 2. 公网域名统一走同源缓存代理 /api/icon/{host}（服务端持久化 30 天，浏览器强缓存 7 天）
// 3. 任何获取不到的图标，浏览器自动写入 7 天 localStorage 负缓存，二次访问 0 请求直接显示名称徽标

const MISS_KEY = 'haonav_icon_miss_v1'
const MISS_TTL_MS = 7 * 24 * 3600 * 1000

// 12 组低饱和高级莫兰迪淡彩配色（柔和浅底 + 同色系深字 + 极细描边，耐看不刺眼）
const PASTEL_PALETTE = [
  { bg: '#eaf1fb', fg: '#3b5f9e', bd: '#dce7f7' }, // 雾霭蓝
  { bg: '#e7f4ef', fg: '#2f6f58', bd: '#d6ebe2' }, // 鼠尾草绿
  { bg: '#f0ecfa', fg: '#5e4b96', bd: '#e2dbf5' }, // 淡丁香紫
  { bg: '#fbf0e6', fg: '#9a5b32', bd: '#f4e2d2' }, // 暖杏陶土
  { bg: '#f9edf2', fg: '#964b68', bd: '#f0dce5' }, // 烟雾豆沙
  { bg: '#e8f4f7', fg: '#2d6a7c', bd: '#d5e9ee' }, // 冰川浅青
  { bg: '#f7f3e4', fg: '#8c6d2f', bd: '#ede5cc' }, // 淡麦穗金
  { bg: '#eceffa', fg: '#465496', bd: '#dce1f5' }, // 柔靛蓝
  { bg: '#eaf5f2', fg: '#2e6e63', bd: '#d8ebe6' }, // 浅松石
  { bg: '#faeeee', fg: '#9c4c4c', bd: '#f2dede' }, // 柔砖红
  { bg: '#f3eef8', fg: '#6b4d8e', bd: '#e7def2' }, // 薰衣灰紫
  { bg: '#edf2f7', fg: '#475569', bd: '#dfe7f0' }, // 云雾石板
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

/** 根据书签名称确定性生成柔和低饱和莫兰迪徽标样式 */
export function monogramStyle(title, fallbackUrl = '') {
  const s = (title || fallbackUrl || 'HaoNav').trim()
  let hash = 0
  for (let i = 0; i < s.length; i++) {
    hash = ((hash << 5) - hash + s.charCodeAt(i)) | 0
  }
  const p = PASTEL_PALETTE[Math.abs(hash) % PASTEL_PALETTE.length]
  return { background: p.bg, color: p.fg, border: `1px solid ${p.bd}` }
}
