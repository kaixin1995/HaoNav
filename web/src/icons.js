// 智能图标与名称徽标生成工具：
// 1. 内网/回环/私网 IP 直接跳过外部 favicon 接口，零浪费请求
// 2. 自动为 favicon.im 附加 throw-error-on-404=true，彻底告别灰色默认 "f" 占位图
// 3. 任何无法获取图标的书签，均按名称稳定生成高颜值彩色渐变文字徽标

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

export function extractHost(url) {
  try { return new URL(url).hostname.toLowerCase() } catch { return '' }
}

/** 判断是否为内网 / 本机 / 私有地址（外部 favicon 服务绝对无法访问） */
export function isIntranetHost(host) {
  if (!host) return true
  const h = host.replace(/^\[|\]$/g, '').toLowerCase()
  if (h === 'localhost' || h.endsWith('.local') || h.endsWith('.lan') || h.endsWith('.internal') || h.endsWith('.home')) return true
  if (h.includes(':')) {
    // IPv6 loopback / unique local / link-local
    return h === '::1' || h.startsWith('fc') || h.startsWith('fd') || h.startsWith('fe80')
  }
  const m = h.match(/^(\d{1,3})\.(\d{1,3})\.(\d{1,3})\.(\d{1,3})$/)
  if (m) {
    const [a, b] = [Number(m[1]), Number(m[2])]
    if (a === 10 || a === 127 || a === 0) return true
    if (a === 192 && b === 168) return true
    if (a === 172 && b >= 16 && b <= 31) return true
    if (a === 169 && b === 254) return true
    if (a === 100 && b >= 64 && b <= 127) return true // Tailscale / CGNAT
    return false
  }
  return !h.includes('.')
}

export function isIntranetUrl(url) {
  return isIntranetHost(extractHost(url))
}

/** 解析最终尝试加载的图片地址；返回空字符串表示直接使用文字徽标 */
export function resolveFaviconUrl(link, iconApiTemplate) {
  if (link.iconurl && link.iconurl.trim()) return link.iconurl.trim()
  const host = extractHost(link.url)
  if (!host || isIntranetHost(host)) return ''
  let tpl = (iconApiTemplate || 'https://favicon.im/{host}?larger=true').trim()
  let url = tpl.replaceAll('{host}', host)
  // 对 favicon.im 自动附加 throw-error-on-404=true，避免返回灰色 "f" 占位 SVG
  if (/^https?:\/\/[^/]*favicon\.im\//i.test(url) && !url.includes('throw-error-on-404')) {
    url += (url.includes('?') ? '&' : '?') + 'throw-error-on-404=true'
  }
  return url
}

/** 根据书签名称智能提取 1~2 位高辨识度徽标字 */
export function monogramText(title, fallbackUrl = '') {
  const raw = (title || '').trim().replace(/^[\s\-_•·【\[（(]+/, '')
  const text = raw || extractHost(fallbackUrl) || '?'
  // 中文 / 日韩文：取首个汉字，视觉最饱满清晰
  if (/^[\u4e00-\u9fff\u3040-\u30ff\uac00-\ud7af]/.test(text)) {
    return text.slice(0, 1)
  }
  // 英文/数字：优先按分隔符或驼峰取首字母（如 OpenList -> OL, draw-io -> DI, WebSSH -> WS）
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
