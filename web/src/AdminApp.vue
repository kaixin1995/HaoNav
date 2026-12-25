<template>
  <div class="adm-shell">
    <!-- Toast 通知 -->
    <div v-if="msg.text" :class="['adm-toast', msg.ok ? 'ok' : 'err']">{{ msg.text }}</div>

    <!-- ============ 登录页 ============ -->
    <div v-if="!logged" class="adm-login-mask">
      <div class="adm-login">
        <div class="adm-login-logo">🧭</div>
        <h3>{{ site.title || 'HaoNav' }} 管理后台</h3>
        <p>请使用管理员账号登录以管理多空间书签与主题</p>
        <div class="adm-form">
          <label>
            用户名
            <input v-model="loginForm.username" type="text" autocomplete="username" placeholder="请输入管理员用户名" />
          </label>
          <label>
            密码
            <input v-model="loginForm.password" type="password" autocomplete="current-password" placeholder="请输入密码" @keyup.enter="doLogin" />
          </label>
          <button class="btn btn-block" @click="doLogin" style="margin-top:6px;padding:11px">登 录 后 台</button>
        </div>
        <div style="margin-top:16px">
          <a href="/" style="font-size:12.5px;color:#64748b">← 返回前台导航</a>
        </div>
      </div>
    </div>

    <!-- ============ 主框架：侧栏 + 顶栏 + 内容 ============ -->
    <template v-else>
      <aside class="adm-side">
        <div class="adm-side-logo">
          <span class="adm-side-logo-ico">🧭</span>
          <span>{{ site.title || 'HaoNav' }}</span>
        </div>
        <nav>
          <a :class="{ active: tab === 'spaces' }" @click="tab = 'spaces'">
            <i class="fa fa-th-large"></i> 空间管理
            <span class="badge">{{ spaces.length }}</span>
          </a>
          <a :class="{ active: tab === 'links' }" @click="tab = 'links'">
            <i class="fa fa-bookmark-o"></i> 链接管理
            <span class="badge">{{ links.length }}</span>
          </a>
          <a :class="{ active: tab === 'cats' }" @click="tab = 'cats'">
            <i class="fa fa-folder-open-o"></i> 分类管理
            <span class="badge">{{ categories.length }}</span>
          </a>
          <a :class="{ active: tab === 'check' }" @click="tab = 'check'; loadStats()">
            <i class="fa fa-heartbeat"></i> 检测中心
            <span v-if="stats.dead" class="badge red">{{ stats.dead }}</span>
          </a>
          <a :class="{ active: tab === 'settings' }" @click="tab = 'settings'">
            <i class="fa fa-paint-brush"></i> 外观与设置
          </a>
          <a :class="{ active: tab === 'data' }" @click="tab = 'data'">
            <i class="fa fa-exchange"></i> 导入与导出
          </a>
          <a :class="{ active: tab === 'pass' }" @click="tab = 'pass'; loadSecurity()">
            <i class="fa fa-shield"></i> 安全与密钥
            <span v-if="hasWeakCred" class="badge red">!</span>
          </a>
        </nav>
        <div class="adm-side-foot">
          <a :href="currentSpaceUrl" target="_blank"><i class="fa fa-external-link"></i> 打开当前空间</a>
          <a href="#" @click.prevent="doLogout"><i class="fa fa-sign-out"></i> 退出登录</a>
        </div>
      </aside>

      <div class="adm-content">
        <header class="adm-topbar">
          <div>
            <h2>
              {{ tabMeta.title }}
              <span class="adm-topbar-sub">{{ tabMeta.sub }}</span>
            </h2>
          </div>
          <div style="display:flex;gap:10px;align-items:center;flex-wrap:wrap">
            <!-- 全局空间选择器（在链接/分类/检测/导入导出页显示） -->
            <div v-if="['links','cats','check','data'].includes(tab)" class="adm-space-picker">
              <span>当前空间</span>
              <select v-model.number="activeSpaceId" @change="onSpaceChange">
                <option v-for="sp in spaces" :key="sp.id" :value="sp.id">
                  {{ sp.name }} (/s/{{ sp.slug }}){{ sp.is_default ? ' · 默认' : '' }}
                </option>
              </select>
            </div>
            <button v-if="tab === 'spaces'" class="btn btn-sm" @click="openSpaceForm()">＋ 新建空间</button>
            <button v-if="tab === 'links'" class="btn btn-sm" @click="openLinkForm()">＋ 新增链接</button>
            <button v-if="tab === 'cats'" class="btn btn-sm" @click="openCatForm()">＋ 新增分类</button>
            <a :href="currentSpaceUrl" target="_blank" class="btn btn-ghost btn-sm">🏠 前台预览</a>
          </div>
        </header>

        <main class="adm-main">
          <!-- 外网安全告警条：仍使用默认用户名或初始密码时强提示 -->
          <div v-if="hasWeakCred && tab !== 'pass'" class="adm-sec-alert">
            <div>
              <strong>⚠️ 公网安全风险提醒：</strong>
              检测到当前仍在使用
              <span v-if="security.is_default_username">默认用户名 <code>admin</code></span>
              <span v-if="security.is_default_username && security.is_default_password"> 和 </span>
              <span v-if="security.is_default_password">初始密码 <code>123456</code></span>，
              部署到外网前请务必立即自定义！
            </div>
            <button class="btn btn-danger btn-sm" @click="tab = 'pass'; loadSecurity()">立即加固 →</button>
          </div>
          <!-- ============ 空间管理 ============ -->
          <template v-if="tab === 'spaces'">
            <div class="adm-stats">
              <div class="adm-stat blue"><b>{{ spaces.length }}</b><span>导航空间数</span></div>
              <div class="adm-stat"><b>{{ spaces.reduce((s, x) => s + x.cat_count, 0) }}</b><span>全站总分类</span></div>
              <div class="adm-stat green"><b>{{ spaces.reduce((s, x) => s + x.link_count, 0) }}</b><span>全站总书签</span></div>
              <div class="adm-stat amber"><b>{{ spaces.reduce((s, x) => s + x.click_count, 0) }}</b><span>全站总点击</span></div>
            </div>

            <div class="space-grid">
              <div v-for="sp in spaces" :key="sp.id" class="space-card" :class="{ active: sp.id === activeSpaceId }">
                <div class="space-card-head">
                  <div class="space-card-ico"><i :class="spIcon(sp)"></i></div>
                  <div class="space-card-title">
                    <div style="display:flex;align-items:center;gap:6px;flex-wrap:wrap">
                      <strong>{{ sp.name }}</strong>
                      <span v-if="sp.is_default" class="pill pill-blue">默认主页</span>
                      <span :class="['pill', propClass(sp.property)]">{{ propText(sp.property) }}</span>
                    </div>
                    <a :href="sp.is_default ? '/' : '/s/' + sp.slug" target="_blank" class="space-slug">
                      {{ sp.is_default ? '/' : '/s/' + sp.slug }} <i class="fa fa-external-link"></i>
                    </a>
                  </div>
                </div>
                <p class="space-card-desc">{{ sp.description || sp.subtitle || '独立导航空间' }}</p>
                <div class="space-card-meta">
                  <span class="pill pill-gray">🎨 {{ themeLabel(sp.theme) }}</span>
                  <span class="pill pill-gray">权重 {{ sp.weight }}</span>
                </div>
                <div class="space-card-stats">
                  <div><b>{{ sp.cat_count }}</b><span>分类</span></div>
                  <div><b>{{ sp.link_count }}</b><span>书签</span></div>
                  <div><b>{{ sp.click_count }}</b><span>点击</span></div>
                </div>
                <div class="space-card-foot">
                  <button class="btn btn-sm" @click="enterSpace(sp.id)">管理书签</button>
                  <button class="btn btn-ghost btn-sm" @click="openSpaceForm(sp)">编辑</button>
                  <button v-if="spaces.length > 1" class="btn btn-danger btn-sm" @click="delSpace(sp)">删</button>
                </div>
              </div>
            </div>
          </template>

          <!-- ============ 链接管理 ============ -->
          <template v-if="tab === 'links'">
            <div class="adm-stats">
              <div class="adm-stat blue"><b>{{ links.length }}</b><span>本空间书签</span></div>
              <div class="adm-stat"><b>{{ categories.length }}</b><span>本空间分类</span></div>
              <div class="adm-stat amber"><b>{{ privateCount }}</b><span>私有 / 隐藏</span></div>
              <div class="adm-stat green"><b>{{ totalClicks }}</b><span>累计点击</span></div>
            </div>

            <div class="adm-card">
              <div class="adm-toolbar">
                <input v-model="linkKw" type="text" placeholder="搜索标题 / URL / 描述…" style="width:210px" />
                <select v-model="linkCat">
                  <option :value="0">全部分类</option>
                  <option v-for="c in flatCatOptions" :key="c.id" :value="c.id">{{ c.label }}</option>
                </select>
                <select v-model="linkProp">
                  <option value="-1">可见性：全部</option>
                  <option value="0">🌐 公开</option>
                  <option value="1">🔒 私有</option>
                  <option value="2">👁 隐藏</option>
                </select>
                <select v-model="linkCheck">
                  <option value="-1">检测：全部</option>
                  <option value="1">✅ 正常</option>
                  <option value="2">❌ 失效</option>
                  <option value="3">⏱ 超时</option>
                  <option value="0">未检测</option>
                </select>
                <span class="toolbar-right">
                  <label class="chk">
                    <input type="checkbox" :checked="allPageSelected" @change="toggleSelectAll" /> 本页全选
                  </label>
                  <button v-if="selected.size" class="btn btn-ghost btn-sm" @click="openMoveModal">
                    📦 移动到… ({{ selected.size }})
                  </button>
                  <button v-if="selected.size" class="btn btn-ghost btn-sm" @click="batchCheck">
                    🩺 检测 ({{ selected.size }})
                  </button>
                  <button v-if="selected.size" class="btn btn-danger btn-sm" @click="batchDelete">
                    删除 ({{ selected.size }})
                  </button>
                  <span style="color:#64748b;font-size:12.5px">共 {{ filteredLinks.length }} 条</span>
                </span>
              </div>

              <div class="adm-table-wrap">
                <table class="adm-table">
                  <thead>
                    <tr>
                      <th style="width:32px"></th>
                      <th>ID</th>
                      <th>标题</th>
                      <th>主地址</th>
                      <th>分类</th>
                      <th>可见性</th>
                      <th>检测</th>
                      <th>点击</th>
                      <th style="width:128px">操作</th>
                    </tr>
                  </thead>
                  <tbody>
                    <tr v-for="l in pagedLinks" :key="l.id">
                      <td><input type="checkbox" :checked="selected.has(l.id)" @change="toggleSelect(l.id)" /></td>
                      <td style="color:#94a3b8">{{ l.id }}</td>
                      <td>
                        <div class="adm-link-title">
                          <span class="adm-ico-wrap">
                            <span class="adm-mini-mono" :style="monogramStyle(l.title, l.url)">{{ monogramText(l.title, l.url) }}</span>
                            <img
                              v-if="iconOf(l)"
                              :key="iconOf(l)"
                              :src="iconOf(l)"
                              class="adm-mini-ico"
                              alt=""
                              loading="lazy"
                              referrerpolicy="no-referrer"
                              @load="$event.target.style.opacity = '1'"
                              @error="$event.target.style.display = 'none'"
                            />
                          </span>
                          <span>{{ l.title }}</span>
                          <span v-if="l.topping" class="pill pill-blue">顶</span>
                          <span v-if="l.urls && l.urls.length > 1" class="pill pill-blue" :title="l.urls.map(u => u.url).join('\n')">
                            📍{{ l.urls.length }}
                          </span>
                        </div>
                      </td>
                      <td class="adm-url-cell" :title="l.url">
                        <a :href="l.url" target="_blank" rel="noopener">{{ l.url }}</a>
                      </td>
                      <td>{{ catName(l.fid) }}</td>
                      <td><span :class="['pill', propClass(l.property)]">{{ propText(l.property) }}</span></td>
                      <td>
                        <span :class="['pill', checkClass(l.check_status)]" :title="l.check_ms ? `${l.check_ms}ms / HTTP ${l.check_code}` : ''">
                          {{ checkText(l.check_status) }}
                        </span>
                      </td>
                      <td>{{ l.click }}</td>
                      <td>
                        <div style="display:flex;gap:6px">
                          <button class="btn btn-ghost btn-sm" @click="openLinkForm(l)">编辑</button>
                          <button class="btn btn-danger btn-sm" @click="delLink(l)">删</button>
                        </div>
                      </td>
                    </tr>
                    <tr v-if="pagedLinks.length === 0">
                      <td colspan="9" style="text-align:center;color:#94a3b8;padding:36px">暂无匹配的链接</td>
                    </tr>
                  </tbody>
                </table>
              </div>

              <div class="adm-pager" v-if="pages > 1">
                <button :disabled="page <= 1" @click="page--">‹ 上一页</button>
                <span>第 {{ page }} / {{ pages }} 页</span>
                <button :disabled="page >= pages" @click="page++">下一页 ›</button>
              </div>
            </div>
          </template>

          <!-- ============ 分类管理 ============ -->
          <div v-if="tab === 'cats'" class="adm-card">
            <div class="adm-table-wrap">
              <table class="adm-table">
                <thead>
                  <tr>
                    <th>ID</th>
                    <th>分类名称</th>
                    <th>父分类</th>
                    <th>描述</th>
                    <th>权重</th>
                    <th>可见性</th>
                    <th>站点数</th>
                    <th style="width:128px">操作</th>
                  </tr>
                </thead>
                <tbody>
                  <tr v-for="c in orderedCategories" :key="c.id">
                    <td style="color:#94a3b8">{{ c.id }}</td>
                    <td>
                      <div :style="{ paddingLeft: c.fid ? '22px' : '0', display: 'flex', alignItems: 'center', gap: '8px', fontWeight: c.fid ? 500 : 700 }">
                        <span style="width:20px;text-align:center;color:#3b82f6">
                          <i v-if="catIcon(c)" :class="catIcon(c)"></i>
                          <template v-else>{{ c.font_icon || '📁' }}</template>
                        </span>
                        <span>{{ c.fid ? '└ ' : '' }}{{ c.name }}</span>
                      </div>
                    </td>
                    <td style="color:#64748b">{{ c.fid ? catName(c.fid) : '一级分类' }}</td>
                    <td class="adm-url-cell">{{ c.description || '—' }}</td>
                    <td>{{ c.weight }}</td>
                    <td><span :class="['pill', propClass(c.property)]">{{ propText(c.property) }}</span></td>
                    <td><span class="pill pill-gray">{{ links.filter(l => l.fid === c.id).length }}</span></td>
                    <td>
                      <div style="display:flex;gap:6px">
                        <button class="btn btn-ghost btn-sm" @click="openCatForm(c)">编辑</button>
                        <button class="btn btn-danger btn-sm" @click="delCat(c)">删</button>
                      </div>
                    </td>
                  </tr>
                  <tr v-if="orderedCategories.length === 0">
                    <td colspan="8" style="text-align:center;color:#94a3b8;padding:36px">当前空间暂无分类，请点击右上角「新增分类」</td>
                  </tr>
                </tbody>
              </table>
            </div>
          </div>

          <!-- ============ 检测中心 ============ -->
          <div v-if="tab === 'check'">
            <div class="adm-stats">
              <div class="adm-stat"><b>{{ stats.total || 0 }}</b><span>本空间书签</span></div>
              <div class="adm-stat green"><b>{{ stats.ok || 0 }}</b><span>✅ 正常</span></div>
              <div class="adm-stat red"><b>{{ stats.dead || 0 }}</b><span>❌ 失效</span></div>
              <div class="adm-stat amber"><b>{{ stats.timeout || 0 }}</b><span>⏱ 超时</span></div>
              <div class="adm-stat gray"><b>{{ stats.unknown || 0 }}</b><span>未检测</span></div>
            </div>

            <div class="adm-card">
              <div class="adm-toolbar">
                <button class="btn btn-sm" :disabled="checkJob && checkJob.state === 'running'" @click="startCheck(false, activeSpaceId)">
                  🩺 检测当前空间
                </button>
                <button class="btn btn-ghost btn-sm" :disabled="checkJob && checkJob.state === 'running'" @click="startCheck(false, 0)">
                  🌐 检测全部空间
                </button>
                <button class="btn btn-ghost btn-sm" :disabled="checkJob && checkJob.state === 'running'" @click="startCheck(true, activeSpaceId)">
                  🔁 仅重测本空间失效
                </button>
                <select v-if="checkJob && checkJob.results.length" v-model="checkResultFilter">
                  <option value="-1">结果筛选：全部</option>
                  <option value="2">❌ 仅看失效</option>
                  <option value="3">⏱ 仅看超时</option>
                  <option value="1">✅ 仅看正常</option>
                </select>
                <span v-if="checkJob" class="toolbar-right" style="font-size:13px;color:#64748b">
                  {{ checkJob.state === 'running' ? '正在检测…' : '检测完成' }} {{ checkJob.done }} / {{ checkJob.total }}
                </span>
              </div>

              <div v-if="checkJob" class="adm-progress">
                <div class="adm-progress-bar" :style="{ width: (checkJob.total ? (checkJob.done / checkJob.total * 100) : 100) + '%' }"></div>
              </div>

              <div v-if="filteredCheckResults.length" class="adm-table-wrap">
                <table class="adm-table">
                  <thead>
                    <tr><th>书签</th><th>地址</th><th>状态</th><th>HTTP</th><th>耗时</th><th>说明</th></tr>
                  </thead>
                  <tbody>
                    <tr v-for="r in filteredCheckResults" :key="r.id + r.url">
                      <td style="font-weight:600">{{ linkTitle(r.id) }}</td>
                      <td class="adm-url-cell" :title="r.url">{{ r.url }}</td>
                      <td><span :class="['pill', checkClass(r.status)]">{{ checkText(r.status) }}</span></td>
                      <td>{{ r.code || '—' }}</td>
                      <td>{{ r.ms }}ms</td>
                      <td class="adm-url-cell">{{ r.note || '—' }}</td>
                    </tr>
                  </tbody>
                </table>
              </div>
              <p v-else style="color:#64748b;font-size:13px;padding:12px 0">
                点击上方按钮发起批量检测：HEAD 请求优先（405/501 自动回退 GET），12 秒超时，16 并发；401/403/429 视为存活。
              </p>
            </div>
          </div>

          <!-- ============ 外观与站点设置 ============ -->
          <template v-if="tab === 'settings'">
            <div class="adm-card">
              <h3>🎨 全站默认主题与布局（8 套独立架构）</h3>
              <p class="adm-card-sub">设为默认主题后，所有未单独指定主题的空间都将同步使用此布局；如需为某个专题空间（如 GitHub/Docker）单独定制主题，请在「空间管理」中配置</p>
              <div class="theme-gallery">
                <div
                  v-for="t in THEMES"
                  :key="t.id"
                  class="theme-card"
                  :class="{ active: (site.theme || 'baisu') === t.id }"
                  @click="site.theme = t.id"
                >
                  <div class="theme-preview-box" :class="'tp-' + t.preview.mode" :style="{ background: t.preview.bg }">
                    <div
                      v-if="['top-nav','right-side','hero','hud','dock'].includes(t.preview.mode)"
                      class="tp-top"
                      :style="{ background: t.preview.mode === 'hero' ? t.preview.accent : t.preview.side }"
                    >
                      <span class="tp-dot" :style="{ background: t.preview.mode === 'hero' ? '#fff' : t.preview.accent }"></span>
                      <span class="tp-line" :style="{ background: t.preview.mode === 'hero' ? 'rgba(255,255,255,.7)' : t.preview.text }"></span>
                    </div>
                    <div class="tp-body">
                      <div v-if="['left-side','island','hud'].includes(t.preview.mode)" class="theme-preview-side" :style="{ background: t.preview.side }">
                        <div class="theme-preview-bar" :style="{ background: t.preview.accent, width: '75%' }"></div>
                        <div class="theme-preview-bar" :style="{ background: t.preview.text, width: '60%', opacity: .25 }"></div>
                        <div class="theme-preview-bar" :style="{ background: t.preview.text, width: '80%', opacity: .25 }"></div>
                      </div>
                      <div class="theme-preview-main" :class="{ 'tp-tiles': t.preview.mode === 'tiles' }">
                        <div class="theme-preview-tile" :style="{ background: t.preview.card }"></div>
                        <div class="theme-preview-tile" :style="{ background: t.preview.card }"></div>
                        <div class="theme-preview-tile" :style="{ background: t.preview.card }"></div>
                        <div class="theme-preview-tile" :style="{ background: t.preview.accent, opacity: .85 }"></div>
                        <template v-if="t.preview.mode === 'tiles'">
                          <div class="theme-preview-tile" :style="{ background: t.preview.card }"></div>
                          <div class="theme-preview-tile" :style="{ background: t.preview.card }"></div>
                        </template>
                      </div>
                      <div v-if="t.preview.mode === 'right-side'" class="theme-preview-side" :style="{ background: t.preview.side }">
                        <div class="theme-preview-bar" :style="{ background: t.preview.accent, width: '100%', height: '14px' }"></div>
                        <div class="theme-preview-bar" :style="{ background: t.preview.text, width: '70%', opacity: .25 }"></div>
                        <div class="theme-preview-bar" :style="{ background: t.preview.text, width: '85%', opacity: .25 }"></div>
                      </div>
                    </div>
                  </div>
                  <div class="theme-card-name">
                    <span>{{ t.name }}</span>
                    <span v-if="(site.theme || 'baisu') === t.id" class="pill pill-blue">默认</span>
                  </div>
                  <div class="theme-card-desc">{{ t.desc }}</div>
                </div>
              </div>
            </div>

            <div class="adm-card">
              <h3>⚙️ 基础信息与挂件</h3>
              <div class="adm-form">
                <label>站点标题<input v-model="site.title" /></label>
                <label>副标题<input v-model="site.subtitle" /></label>
                <label class="full">Logo 图片 URL<input v-model="site.logo" placeholder="留空使用渐变首字徽标" /></label>
                <label class="full">站点描述<input v-model="site.description" /></label>
                <label>SEO 关键词<input v-model="site.keyword" /></label>
                <label>页脚版权文案<input v-model="site.footer" /></label>
                <label class="full">默认横幅背景图 URL<input v-model="site.banner" placeholder="留空使用主题专属渐变" /></label>
                <label>天气城市（Open-Meteo）<input v-model="site.weather_city" placeholder="如 上海 / 北京 / 深圳" /></label>
                <label class="full">图标 API（{'{host}'} 为域名占位）<input v-model="site.icon_api" /></label>
                <label class="adm-check-label full">
                  <input type="checkbox" v-model="site.private" :true-value="1" :false-value="0" style="width:auto" />
                  <span>开启全站私有模式（未登录访客无法浏览任何空间与书签）</span>
                </label>
              </div>
              <div style="margin-top:18px">
                <button class="btn" @click="saveSite">💾 保存全部设置</button>
              </div>
            </div>
          </template>

          <!-- ============ 导入导出 ============ -->
          <div v-if="tab === 'data'" class="adm-card">
            <h3>📦 书签导入与导出（当前目标空间：{{ activeSpace?.name || '默认空间' }}）</h3>
            <p class="adm-card-sub">
              支持标准 Netscape 书签 HTML 格式。导出/导入均作用于右上角选中的「当前空间」；重复 URL 在同空间内自动更新。
            </p>
            <div style="display:flex;gap:12px;margin-bottom:16px;flex-wrap:wrap;align-items:center">
              <a class="btn btn-sm" :href="'/api/admin/export?spaceId=' + activeSpaceId" download>⬇ 导出本空间书签 (.html)</a>
            </div>
            <div class="adm-dropzone">
              <p style="font-size:13.5px;font-weight:600;margin-bottom:8px">选择浏览器导出的书签 HTML 文件</p>
              <input type="file" accept=".html,.htm" @change="onImportFile" style="font-size:13px" />
            </div>
            <textarea
              v-model="importText"
              rows="10"
              placeholder="或直接将 Netscape 书签 HTML 内容粘贴到这里…"
              style="width:100%;border:1px solid #dbe3ee;border-radius:10px;padding:12px;font-size:12.5px;font-family:ui-monospace,monospace;outline:none"
            ></textarea>
            <div style="margin-top:12px">
              <button class="btn" @click="doImport">⬆ 导入到「{{ activeSpace?.name }}」</button>
            </div>
          </div>

          <!-- ============ 安全与密钥 ============ -->
          <template v-if="tab === 'pass'">
            <div class="adm-stats">
              <div class="adm-stat" :class="security.is_default_username ? 'red' : 'green'">
                <b>{{ security.username || '—' }}</b>
                <span>{{ security.is_default_username ? '⚠️ 默认用户名（建议修改）' : '✅ 已自定义用户名' }}</span>
              </div>
              <div class="adm-stat" :class="security.is_default_password ? 'red' : 'green'">
                <b>{{ security.is_default_password ? '初始弱密' : '安全密码' }}</b>
                <span>{{ security.is_default_password ? '⚠️ 仍为 123456，请立即改密' : '✅ PBKDF2-SHA256×10万次加盐' }}</span>
              </div>
              <div class="adm-stat blue">
                <b>{{ security.blocked_logins || 0 }}</b>
                <span>已拦截失败登录</span>
              </div>
              <div class="adm-stat amber">
                <b>{{ security.rate_limited || 0 }}</b>
                <span>已触发限流拦截</span>
              </div>
            </div>

            <div class="adm-sec-grid">
              <div class="adm-card">
                <h3>🔑 自定义管理员用户名与密码</h3>
                <p class="adm-card-sub">
                  支持修改用户名（3~32 位字母/数字/下划线/点/中划线）和/或密码（至少 8 位）。修改后会自动作废所有其他设备的登录 Cookie。
                </p>
                <div class="adm-form" style="grid-template-columns:1fr">
                  <label>当前密码（验证身份必填）
                    <input v-model="credForm.old_password" type="password" autocomplete="current-password" placeholder="输入当前登录密码" />
                  </label>
                  <label>新用户名（可自定义替换 admin）
                    <input v-model="credForm.new_username" type="text" autocomplete="username" placeholder="如 my_nav_owner" />
                  </label>
                  <label>新密码（留空则仅修改用户名，修改时至少 8 位）
                    <input v-model="credForm.new_password" type="password" autocomplete="new-password" placeholder="建议字母 + 数字 + 符号，至少 8 位" />
                  </label>
                  <label>确认新密码
                    <input v-model="credForm.confirm_password" type="password" autocomplete="new-password" placeholder="再次输入新密码" />
                  </label>
                </div>
                <div style="margin-top:16px">
                  <button class="btn" @click="doUpdateCredentials">💾 保存新凭据</button>
                </div>
              </div>

              <div style="display:flex;flex-direction:column;gap:18px">
                <div class="adm-card" style="margin-bottom:0">
                  <h3>🔐 API Token（供脚本 / 自动化调用）</h3>
                  <p class="adm-card-sub">在请求头附带 <code>X-HaoNav-Token</code> 即可调用管理接口。若怀疑泄露，请立即重置。</p>
                  <div class="adm-token-box">
                    <span style="flex:1">{{ apiToken || '加载中…' }}</span>
                    <button class="btn btn-ghost btn-sm" @click="copyToken">复制</button>
                    <button class="btn btn-danger btn-sm" @click="rotateToken">🔄 重置</button>
                  </div>
                </div>

                <div class="adm-card" style="margin-bottom:0">
                  <h3>🛡️ 会话与外网防护态势</h3>
                  <ul class="sec-checklist">
                    <li><span>最近登录记录</span><b>{{ security.last_login_time ? `${security.last_login_ip} · ${security.last_login_time}` : '当前会话' }}</b></li>
                    <li><span>登录防爆破锁定</span><b class="pill pill-green">已开启（5次失败锁15分钟）</b></li>
                    <li><span>死链检测防 SSRF</span><b class="pill pill-green">已开启（拦截私网/云元数据）</b></li>
                    <li><span>XSS 协议过滤 + CSP</span><b class="pill pill-green">已开启（仅放行 HTTP/HTTPS）</b></li>
                    <li><span>响应压缩与 ETag 缓存</span><b class="pill pill-green">Brotli/Gzip + 内存缓存</b></li>
                  </ul>
                  <div style="margin-top:14px">
                    <button class="btn btn-ghost btn-sm" @click="revokeSessions">🚪 强制注销其他所有设备会话</button>
                  </div>
                </div>
              </div>
            </div>
          </template>
        </main>
      </div>

      <!-- ============ 空间编辑 Modal ============ -->
      <div v-if="editingSpace" class="adm-modal-mask" @click.self="editingSpace = null">
        <div class="adm-modal" style="width:600px">
          <h3>{{ editingSpace.id ? '编辑空间 · ' + editingSpace.name : '新建导航空间' }}</h3>
          <div class="adm-form">
            <label>空间名称<input v-model="editingSpace.name" placeholder="如 GitHub / Docker" /></label>
            <label>URL 标识（/s/标识）<input v-model="editingSpace.slug" placeholder="如 github / docker" /></label>
            <label>副标题<input v-model="editingSpace.subtitle" placeholder="简短副标题（可选）" /></label>
            <label>专属主题布局
              <select v-model="editingSpace.theme">
                <option value="">跟随全站默认（{{ themeLabel(site.theme) }}）</option>
                <option v-for="t in THEMES" :key="t.id" :value="t.id">{{ t.name }} — {{ t.desc }}</option>
              </select>
            </label>
            <label class="full">简介描述<input v-model="editingSpace.description" placeholder="空间简介（可选）" /></label>
            <label class="full">自定义横幅背景图 URL<input v-model="editingSpace.banner" placeholder="留空跟随全站或主题默认渐变" /></label>
            <label>可见性
              <select v-model.number="editingSpace.property">
                <option :value="0">🌐 公开</option>
                <option :value="1">🔒 私有（登录后可见）</option>
                <option :value="2">👁‍🗨 隐藏（仅后台可见）</option>
              </select>
            </label>
            <label>排序权重（越大越靠前）<input v-model.number="editingSpace.weight" type="number" /></label>
            <label>图标类名<input v-model="editingSpace.icon" placeholder="如 fa-github / fa-cubes" /></label>
            <label class="adm-check-label">
              <input type="checkbox" v-model="editingSpace.is_default" :true-value="1" :false-value="0" style="width:auto" />
              <span>设为默认主页（访问 / 时展示）</span>
            </label>
            <div class="full">
              <div style="font-size:12px;color:#64748b;margin-bottom:4px">快捷选择空间图标：</div>
              <div class="icon-picks">
                <button
                  v-for="ic in SPACE_ICONS"
                  :key="ic"
                  type="button"
                  class="icon-pick-btn"
                  :class="{ active: editingSpace.icon === ic }"
                  :title="ic"
                  @click="editingSpace.icon = ic"
                >
                  <i :class="'fa ' + ic"></i>
                </button>
              </div>
            </div>
          </div>
          <div class="adm-modal-foot">
            <button class="btn btn-ghost" @click="editingSpace = null">取消</button>
            <button class="btn" @click="saveSpace">保存空间</button>
          </div>
        </div>
      </div>

      <!-- ============ 批量跨空间移动链接 Modal ============ -->
      <div v-if="movingModal" class="adm-modal-mask" @click.self="movingModal = false">
        <div class="adm-modal" style="width:480px">
          <h3>📦 移动选中的 {{ selected.size }} 条书签</h3>
          <div class="adm-form" style="grid-template-columns:1fr">
            <label>目标空间
              <select v-model.number="moveTarget.spaceId" @change="onMoveSpaceChange">
                <option v-for="sp in spaces" :key="sp.id" :value="sp.id">{{ sp.name }} (/s/{{ sp.slug }})</option>
              </select>
            </label>
            <label>目标分类
              <select v-model.number="moveTarget.fid">
                <option v-for="c in moveTargetCats" :key="c.id" :value="c.id">
                  {{ c.fid ? '　└ ' + c.name : c.name }}
                </option>
              </select>
            </label>
            <p v-if="moveTargetCats.length === 0" style="color:#dc2626;font-size:12.5px">
              该目标空间尚无分类，请先在该空间创建一个分类。
            </p>
          </div>
          <div class="adm-modal-foot">
            <button class="btn btn-ghost" @click="movingModal = false">取消</button>
            <button class="btn" :disabled="!moveTarget.fid" @click="confirmMove">确认移动</button>
          </div>
        </div>
      </div>

      <!-- ============ 链接编辑 Modal ============ -->
      <div v-if="editingLink" class="adm-modal-mask" @click.self="editingLink = null">
        <div class="adm-modal">
          <h3>{{ editingLink.id ? '编辑链接 #' + editingLink.id : '新增链接' }}</h3>
          <div class="adm-form">
            <label>标题<input v-model="editingLink.title" placeholder="网站名称" /></label>
            <label>所属分类
              <select v-model="editingLink.fid">
                <option v-for="c in flatCatOptions" :key="c.id" :value="c.id">{{ c.label }}</option>
              </select>
            </label>
            <label class="full">描述<input v-model="editingLink.description" placeholder="一句话简介（可选）" /></label>
            <label>权重（越大越靠前）<input v-model.number="editingLink.weight" type="number" /></label>
            <label>可见性
              <select v-model.number="editingLink.property">
                <option :value="0">🌐 公开</option>
                <option :value="1">🔒 私有（登录后可见）</option>
                <option :value="2">👁‍🗨 隐藏（仅后台可见）</option>
              </select>
            </label>
            <label>自定义图标 URL<input v-model="editingLink.iconurl" placeholder="留空自动获取 favicon" /></label>
            <label class="adm-check-label">
              <input type="checkbox" v-model="editingLink.topping" :true-value="1" :false-value="0" style="width:auto" />
              <span>置顶显示</span>
            </label>
          </div>

          <h4 style="margin:18px 0 10px;font-size:13.5px;color:#334155;display:flex;align-items:center;justify-content:space-between">
            <span>地址列表（最多 20 个，第 1 个为主地址）</span>
            <button type="button" class="btn btn-ghost btn-sm" :disabled="fetchingMeta" @click="fetchAdminMeta">
              {{ fetchingMeta ? '识别中…' : '✨ 抓取主地址标题' }}
            </button>
          </h4>
          <div class="adm-urls">
            <div v-for="(u, i) in editingLink.urls" :key="i" class="adm-url-row">
              <span class="adm-url-idx" :class="{ main: i === 0 }">{{ i === 0 ? '主' : i }}</span>
              <input v-model="u.label" placeholder="标签(如 备用1)" style="max-width:120px" />
              <input v-model="u.url" placeholder="https://…" />
              <button v-if="i > 0" class="btn btn-danger btn-sm" @click="editingLink.urls.splice(i, 1)">✕</button>
              <button v-else class="btn btn-ghost btn-sm" disabled title="主地址不可删">—</button>
            </div>
            <div>
              <button
                v-if="editingLink.urls.length < 20"
                class="btn btn-ghost btn-sm"
                @click="editingLink.urls.push({ url: 'https://', label: '备用' + editingLink.urls.length, weight: 0, primary: false })"
              >
                ＋ 添加备用地址
              </button>
              <small v-else style="color:#64748b">已达 20 个地址上限</small>
            </div>
          </div>

          <div class="adm-modal-foot">
            <button class="btn btn-ghost" @click="editingLink = null">取消</button>
            <button class="btn" @click="saveLink">保存链接</button>
          </div>
        </div>
      </div>

      <!-- ============ 分类编辑 Modal ============ -->
      <div v-if="editingCat" class="adm-modal-mask" @click.self="editingCat = null">
        <div class="adm-modal" style="width:540px">
          <h3>{{ editingCat.id ? '编辑分类 #' + editingCat.id : '新增分类' }}</h3>
          <div class="adm-form">
            <label>分类名称<input v-model="editingCat.name" placeholder="如 常用工具" /></label>
            <label>父级分类
              <select v-model.number="editingCat.fid">
                <option :value="0">无（作为一级分类）</option>
                <option
                  v-for="p in categories.filter(x => !x.fid && x.id !== editingCat.id)"
                  :key="p.id"
                  :value="p.id"
                >
                  {{ p.name }}
                </option>
              </select>
            </label>
            <label>权重<input v-model.number="editingCat.weight" type="number" /></label>
            <label>可见性
              <select v-model.number="editingCat.property">
                <option :value="0">🌐 公开</option>
                <option :value="1">🔒 私有（登录后可见）</option>
                <option :value="2">👁‍🗨 隐藏（仅后台可见）</option>
              </select>
            </label>
            <label class="full">描述<input v-model="editingCat.description" placeholder="分类简介（可选）" /></label>
            <label>图标类名（FontAwesome / Layui）
              <input v-model="editingCat.icon" placeholder="如 fa-star / layui-icon-app" />
            </label>
            <label>备用 Emoji 图标
              <input v-model="editingCat.font_icon" placeholder="如 ✨ / 🚀" />
            </label>
            <div class="full">
              <div style="font-size:12px;color:#64748b;margin-bottom:4px">快捷选择常用图标：</div>
              <div class="icon-picks">
                <button
                  v-for="ic in QUICK_ICONS"
                  :key="ic"
                  type="button"
                  class="icon-pick-btn"
                  :class="{ active: editingCat.icon === ic }"
                  :title="ic"
                  @click="editingCat.icon = ic"
                >
                  <i :class="'fa ' + ic"></i>
                </button>
              </div>
            </div>
          </div>
          <div class="adm-modal-foot">
            <button class="btn btn-ghost" @click="editingCat = null">取消</button>
            <button class="btn" @click="saveCat">保存分类</button>
          </div>
        </div>
      </div>
    </template>
  </div>
</template>

<script setup>
import { ref, computed, watch, onMounted, onUnmounted } from 'vue'
import { api, setToken, getToken, probeAdmin } from './api.js'
import { THEMES } from './themes.js'
import { resolveFaviconUrl, iconCacheKey, clearIconMiss, monogramText, monogramStyle } from './icons.js'

const QUICK_ICONS = [
  'fa-star', 'fa-compass', 'fa-code', 'fa-cloud', 'fa-wrench', 'fa-book',
  'fa-film', 'fa-music', 'fa-gamepad', 'fa-shopping-bag', 'fa-graduation-cap',
  'fa-globe', 'fa-server', 'fa-database', 'fa-shield', 'fa-bolt',
]
const SPACE_ICONS = [
  'fa-home', 'fa-github', 'fa-cubes', 'fa-code', 'fa-server', 'fa-cloud',
  'fa-book', 'fa-flask', 'fa-terminal', 'fa-rocket', 'fa-lock', 'fa-briefcase',
]

const TAB_META = {
  spaces: { title: '导航空间管理', sub: '单人多导航本，按主题/场景彻底隔离分类与书签' },
  links: { title: '链接管理', sub: '管理当前空间的书签、多地址与跨空间移动' },
  cats: { title: '分类管理', sub: '组织当前空间的一/二级分类树与图标' },
  check: { title: '失效检测中心', sub: '批量探测当前空间或全站书签可用性' },
  settings: { title: '外观与站点设置', sub: '定制全站默认主题、横幅、天气与隐私模式' },
  data: { title: '导入与导出', sub: 'Netscape 书签 HTML 迁移与备份' },
  pass: { title: '安全与密钥', sub: '修改管理员密码与查看 API Token' },
}

const logged = ref(false)
const tab = ref('spaces')
const msg = ref({ text: '', ok: true })
const loginForm = ref({ username: '', password: '' })
const spaces = ref([])
const activeSpaceId = ref(1)
const allCategories = ref([])
const categories = ref([])
const links = ref([])
const site = ref({})
const apiToken = ref('')
const security = ref({})
const linkKw = ref('')
const linkCat = ref(0)
const linkProp = ref('-1')
const linkCheck = ref('-1')
const editingSpace = ref(null)
const editingLink = ref(null)
const fetchingMeta = ref(false)
const editingCat = ref(null)
const movingModal = ref(false)
const moveTarget = ref({ spaceId: 1, fid: 0 })
const importText = ref('')
const credForm = ref({ old_password: '', new_username: '', new_password: '', confirm_password: '' })
const selected = ref(new Set())
const page = ref(1)
const pageSize = 15
const stats = ref({})
const checkJob = ref(null)
const checkResultFilter = ref('-1')
let pollTimer = null
let toastTimer = null

const tabMeta = computed(() => TAB_META[tab.value] || TAB_META.links)
const hasWeakCred = computed(() => !!(security.value.is_default_username || security.value.is_default_password))
const activeSpace = computed(() => spaces.value.find((s) => s.id === activeSpaceId.value) || spaces.value[0])
const currentSpaceUrl = computed(() => {
  const sp = activeSpace.value
  return sp && !sp.is_default ? `/s/${sp.slug}` : '/'
})

function toast(text, ok = true) {
  msg.value = { text, ok }
  if (toastTimer) clearTimeout(toastTimer)
  toastTimer = setTimeout(() => (msg.value.text = ''), 3200)
}

function themeLabel(id) {
  if (!id) return '跟随全局'
  return THEMES.find((t) => t.id === id)?.name || id
}
function spIcon(sp) {
  const v = (sp.icon || '').trim()
  if (!v) return 'fa fa-compass'
  return v.startsWith('fa-') ? 'fa ' + v : v
}

// ---- 统计与分类树 ----
const privateCount = computed(() => links.value.filter((l) => l.property !== 0).length)
const totalClicks = computed(() => links.value.reduce((s, l) => s + (l.click || 0), 0))

const orderedCategories = computed(() => {
  const out = []
  const roots = categories.value.filter((c) => !c.fid)
  for (const r of roots) {
    out.push(r)
    for (const ch of categories.value.filter((c) => c.fid === r.id)) out.push(ch)
  }
  const seen = new Set(out.map((c) => c.id))
  for (const c of categories.value) if (!seen.has(c.id)) out.push(c)
  return out
})

const flatCatOptions = computed(() =>
  orderedCategories.value.map((c) => ({ id: c.id, label: c.fid ? `　└ ${c.name}` : c.name })))

const moveTargetCats = computed(() => allCategories.value.filter((c) => c.space_id === moveTarget.value.spaceId))

// ---- 过滤与分页 ----
const filteredLinks = computed(() => {
  const kw = linkKw.value.trim().toLowerCase()
  return links.value.filter((l) =>
    (linkCat.value === 0 || l.fid === linkCat.value) &&
    (linkProp.value === '-1' || l.property === Number(linkProp.value)) &&
    (linkCheck.value === '-1' || l.check_status === Number(linkCheck.value)) &&
    (!kw || l.title.toLowerCase().includes(kw) || l.url.toLowerCase().includes(kw) || (l.description || '').toLowerCase().includes(kw)))
})

watch([linkKw, linkCat, linkProp, linkCheck], () => { page.value = 1 })

const pages = computed(() => Math.max(1, Math.ceil(filteredLinks.value.length / pageSize)))
const pagedLinks = computed(() => filteredLinks.value.slice((page.value - 1) * pageSize, page.value * pageSize))
const allPageSelected = computed(() => pagedLinks.value.length > 0 && pagedLinks.value.every((l) => selected.value.has(l.id)))

const filteredCheckResults = computed(() => {
  if (!checkJob.value?.results?.length) return []
  const list = [...checkJob.value.results].reverse()
  const filtered = checkResultFilter.value === '-1' ? list : list.filter((r) => r.status === Number(checkResultFilter.value))
  return filtered.slice(0, 120)
})

function toggleSelect(id) {
  const s = new Set(selected.value)
  s.has(id) ? s.delete(id) : s.add(id)
  selected.value = s
}
function toggleSelectAll() {
  const s = new Set(selected.value)
  if (allPageSelected.value) pagedLinks.value.forEach((l) => s.delete(l.id))
  else pagedLinks.value.forEach((l) => s.add(l.id))
  selected.value = s
}

// ---- 显示辅助 ----
function catName(fid) { const c = categories.value.find((x) => x.id === fid); return c ? c.name : `#${fid}` }
function linkTitle(id) { const l = links.value.find((x) => x.id === id); return l ? l.title : `#${id}` }
function catIcon(c) {
  const v = (c.icon || '').trim()
  if (!v) return ''
  if (v.startsWith('layui-icon')) return 'layui-icon ' + v
  if (v.startsWith('fa-')) return 'fa ' + v
  return v
}
function iconOf(l) {
  return resolveFaviconUrl(l)
}

async function fetchAdminMeta() {
  if (!editingLink.value) return
  let raw = (editingLink.value.urls[0]?.url || '').trim()
  if (!raw || raw === 'https://') return toast('请先输入主地址', false)
  if (!/^https?:\/\//i.test(raw)) {
    raw = 'https://' + raw
    editingLink.value.urls[0].url = raw
  }
  fetchingMeta.value = true
  try {
    const meta = await api.get('/api/admin/fetch-meta?url=' + encodeURIComponent(raw))
    if (meta?.title) editingLink.value.title = meta.title
    if (meta?.description && !editingLink.value.description) editingLink.value.description = meta.description
    toast(meta?.title ? '已抓取网页标题' : '未读取到网页标题')
  } catch (e) {
    toast(e.message || '内网或受限站点请手动输入名称', false)
  } finally {
    fetchingMeta.value = false
  }
}
const propText = (p) => ({ 0: '🌐 公开', 1: '🔒 私有', 2: '👁 隐藏' }[p] || p)
const propClass = (p) => ({ 0: 'pill-green', 1: 'pill-amber', 2: 'pill-gray' }[p] || 'pill-gray')
const checkText = (s) => ({ 0: '未测', 1: '✅ 正常', 2: '❌ 失效', 3: '⏱ 超时' }[s] || '未测')
const checkClass = (s) => ({ 0: 'pill-gray', 1: 'pill-green', 2: 'pill-red', 3: 'pill-amber' }[s] || 'pill-gray')

// ---- 数据加载 ----
async function loadSpacesAndSite() {
  const [sps, s, allCs] = await Promise.all([
    api.get('/api/admin/spaces'),
    api.get('/api/site'),
    api.get('/api/admin/categories?spaceId=0'),
  ])
  spaces.value = sps
  site.value = s
  allCategories.value = allCs
  if (!sps.some((x) => x.id === activeSpaceId.value)) {
    activeSpaceId.value = sps.find((x) => x.is_default)?.id || sps[0]?.id || 1
  }
}

async function loadSpaceContent() {
  const sid = activeSpaceId.value
  const [cs, ls, st] = await Promise.all([
    api.get('/api/admin/categories?spaceId=' + sid),
    api.get('/api/admin/links?spaceId=' + sid),
    api.get('/api/admin/check/stats?spaceId=' + sid),
  ])
  categories.value = cs
  links.value = ls
  stats.value = st
}

async function loadSecurity() {
  try {
    const sec = await api.get('/api/admin/security')
    security.value = sec
    if (!credForm.value.new_username) credForm.value.new_username = sec.username || ''
  } catch {}
}

async function loadAll() {
  await Promise.all([loadSpacesAndSite(), loadSecurity()])
  await loadSpaceContent()
}

async function onSpaceChange() {
  selected.value = new Set()
  linkCat.value = 0
  page.value = 1
  await loadSpaceContent()
}

async function enterSpace(sid) {
  activeSpaceId.value = sid
  await onSpaceChange()
  tab.value = 'links'
}

async function loadStats() {
  stats.value = await api.get('/api/admin/check/stats?spaceId=' + activeSpaceId.value)
}

async function doLogin() {
  try {
    const data = await api.post('/api/login', loginForm.value)
    setToken(data.token)
    apiToken.value = data.token
    logged.value = true
    await loadAll()
  } catch (e) { toast(e.message, false) }
}
async function doLogout() {
  await api.post('/api/logout').catch(() => {})
  setToken('')
  apiToken.value = ''
  logged.value = false
}

// ---- 空间 CRUD ----
function openSpaceForm(sp = null) {
  editingSpace.value = sp
    ? { ...sp }
    : { id: 0, slug: '', name: '', subtitle: '', description: '', icon: 'fa-compass', theme: '', banner: '', property: 0, weight: 50, is_default: 0 }
}
async function saveSpace() {
  try {
    const sp = editingSpace.value
    if (sp.id) await api.put('/api/admin/spaces/' + sp.id, sp)
    else await api.post('/api/admin/spaces', sp)
    editingSpace.value = null
    await loadAll()
    toast('空间已保存')
  } catch (e) { toast(e.message, false) }
}
async function delSpace(sp) {
  if (!confirm(`确定删除空间「${sp.name}」及其下全部 ${sp.cat_count} 个分类、${sp.link_count} 条书签？此操作不可恢复！`)) return
  try {
    await api.del('/api/admin/spaces/' + sp.id)
    await loadAll()
    toast('空间已删除')
  } catch (e) { toast(e.message, false) }
}

// ---- 批量跨空间移动 ----
function openMoveModal() {
  const other = spaces.value.find((s) => s.id !== activeSpaceId.value) || spaces.value[0]
  moveTarget.value.spaceId = other?.id || activeSpaceId.value
  onMoveSpaceChange()
  movingModal.value = true
}
function onMoveSpaceChange() {
  const firstCat = allCategories.value.find((c) => c.space_id === moveTarget.value.spaceId)
  moveTarget.value.fid = firstCat ? firstCat.id : 0
}
async function confirmMove() {
  try {
    const res = await fetch('/api/admin/links/move', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json', 'X-HaoNav-Token': getToken() },
      credentials: 'same-origin',
      body: JSON.stringify({ ids: [...selected.value], space_id: moveTarget.value.spaceId, fid: moveTarget.value.fid }),
    })
    const json = await res.json()
    if (json.code !== 0) throw new Error(json.msg)
    movingModal.value = false
    selected.value = new Set()
    await loadAll()
    toast(json.msg)
  } catch (e) { toast(e.message, false) }
}

// ---- 链接 CRUD ----
function openLinkForm(l = null) {
  editingLink.value = l
    ? { ...l, urls: (l.urls && l.urls.length ? l.urls : [{ url: l.url, label: '主地址', weight: 0, primary: true }]).map((u) => ({ ...u })) }
    : { id: 0, space_id: activeSpaceId.value, fid: categories.value[0]?.id || 0, title: '', url: 'https://', description: '', weight: 0, property: 0, topping: 0, iconurl: '', urls: [{ url: 'https://', label: '主地址', weight: 0, primary: true }] }
}
async function saveLink() {
  try {
    const l = editingLink.value
    l.space_id = activeSpaceId.value
    if (l.urls?.[0]?.url) l.url = l.urls[0].url
    if (l.id) await api.put('/api/admin/links/' + l.id, l)
    else await api.post('/api/admin/links', l)
    clearIconMiss(iconCacheKey(l))
    editingLink.value = null
    await loadAll()
    toast('链接已保存')
  } catch (e) { toast(e.message, false) }
}
async function delLink(l) {
  if (!confirm(`删除链接「${l.title}」（含全部备用地址）？`)) return
  await api.del('/api/admin/links/' + l.id)
  await loadAll()
  toast('已删除')
}
async function batchDelete() {
  if (!confirm(`删除选中的 ${selected.value.size} 条链接？`)) return
  for (const id of selected.value) await api.del('/api/admin/links/' + id).catch(() => {})
  selected.value = new Set()
  await loadAll()
  toast('批量删除完成')
}

// ---- 分类 CRUD ----
function openCatForm(c = null) {
  editingCat.value = c
    ? { ...c }
    : { id: 0, space_id: activeSpaceId.value, name: '', description: '', weight: 0, property: 0, icon: 'fa-star', font_icon: '', fid: 0 }
}
async function saveCat() {
  try {
    const c = editingCat.value
    c.space_id = activeSpaceId.value
    if (c.id) await api.put('/api/admin/categories/' + c.id, c)
    else await api.post('/api/admin/categories', c)
    editingCat.value = null
    await loadAll()
    toast('分类已保存')
  } catch (e) { toast(e.message, false) }
}
async function delCat(c) {
  if (!confirm(`删除分类「${c.name}」及其下全部链接？`)) return
  await api.del('/api/admin/categories/' + c.id)
  await loadAll()
  toast('已删除')
}

// ---- 设置 / 导入 / 密码 ----
async function saveSite() {
  try {
    await api.put('/api/admin/settings', site.value)
    toast('站点设置与默认主题已保存')
  } catch (e) { toast(e.message, false) }
}
function onImportFile(ev) {
  const file = ev.target.files[0]
  if (!file) return
  const reader = new FileReader()
  reader.onload = () => (importText.value = reader.result)
  reader.readAsText(file)
}
async function doImport() {
  if (!importText.value.trim()) return toast('请先粘贴或选择书签 HTML', false)
  const res = await fetch('/api/admin/import?spaceId=' + activeSpaceId.value, {
    method: 'POST',
    headers: { 'X-HaoNav-Token': getToken(), 'Content-Type': 'text/html' },
    credentials: 'same-origin',
    body: importText.value,
  })
  const json = await res.json()
  toast(json.msg, json.code === 0)
  await loadAll()
}
async function doUpdateCredentials() {
  if (!credForm.value.old_password) return toast('请先输入当前密码以验证身份', false)
  if (credForm.value.new_password && credForm.value.new_password !== credForm.value.confirm_password) {
    return toast('两次输入的新密码不一致', false)
  }
  try {
    const res = await api.post('/api/admin/credentials', {
      old_password: credForm.value.old_password,
      new_username: credForm.value.new_username,
      new_password: credForm.value.new_password,
    })
    credForm.value = { old_password: '', new_username: res.username || credForm.value.new_username, new_password: '', confirm_password: '' }
    await loadSecurity()
    toast('凭据已更新，其他设备会话已自动失效')
  } catch (e) { toast(e.message, false) }
}
async function rotateToken() {
  if (!confirm('重置后旧 API Token 将立即失效，确定重置？')) return
  try {
    const data = await api.post('/api/admin/token/rotate')
    if (data?.token) { setToken(data.token); apiToken.value = data.token }
    toast('API Token 已重置')
  } catch (e) { toast(e.message, false) }
}
async function revokeSessions() {
  if (!confirm('确定强制注销其他所有浏览器和设备的登录状态？')) return
  try {
    await api.post('/api/admin/sessions/revoke')
    toast('已注销其他所有设备会话')
  } catch (e) { toast(e.message, false) }
}
async function copyToken() {
  if (!apiToken.value) return
  try {
    await navigator.clipboard.writeText(apiToken.value)
    toast('Token 已复制到剪贴板')
  } catch { toast('复制失败，请手动复制', false) }
}

// ---- 检测中心 ----
function startPolling(jobId) {
  if (pollTimer) clearInterval(pollTimer)
  pollTimer = setInterval(async () => {
    try {
      const st = await api.get('/api/admin/check/status/' + jobId)
      checkJob.value = st
      if (st.state === 'done') {
        clearInterval(pollTimer)
        pollTimer = null
        await loadAll()
        toast('检测完成')
      }
    } catch {
      clearInterval(pollTimer)
      pollTimer = null
    }
  }, 1500)
}

async function startCheck(deadOnly, spaceId) {
  const body = { deadOnly: !!deadOnly, space_id: spaceId || 0 }
  const data = await api.post('/api/admin/check/start', body)
  checkJob.value = data
  if (data.state !== 'done') startPolling(data.id)
  else toast('没有需要检测的书签')
}

async function batchCheck() {
  const data = await api.post('/api/admin/check/start', { ids: [...selected.value] })
  tab.value = 'check'
  checkJob.value = data
  if (data.state !== 'done') startPolling(data.id)
}

onUnmounted(() => {
  if (pollTimer) clearInterval(pollTimer)
  if (toastTimer) clearTimeout(toastTimer)
})

onMounted(async () => {
  api.get('/api/site').then((s) => { site.value = s }).catch(() => {})
  const auth = await probeAdmin()
  if (auth) {
    apiToken.value = auth.token
    logged.value = true
    await loadAll()
  }
})
</script>
