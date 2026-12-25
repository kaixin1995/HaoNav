<template>
  <div class="hn-page" :class="'layout-' + theme" :data-theme="theme" @click="onGlobalClick">
    <!-- 前台 Toast 轻提示 -->
    <div v-if="toastMsg.text" :class="['adm-toast', toastMsg.ok ? 'ok' : 'err']">{{ toastMsg.text }}</div>
    <!-- ============ 全站私有 / 私有空间门禁 ============ -->
    <div v-if="((site.private === 1 && !loggedIn) || spaceLocked) && booted" class="hn-private-gate">
      <div class="hn-login-box">
        <div class="bs-brand-icon" style="margin:0 auto 4px;width:48px;height:48px;font-size:22px;border-radius:14px">
          <i class="fa fa-lock"></i>
        </div>
        <h3>{{ site.title || '开心导航' }}</h3>
        <p class="hn-login-sub">{{ spaceLocked ? '该导航空间为私有空间，请登录后浏览' : '本站已开启私有模式，请登录后浏览' }}</p>
        <input v-model="loginPass.user" type="text" placeholder="用户名" />
        <input v-model="loginPass.pass" type="password" placeholder="密码" @keyup.enter="doLogin" />
        <button class="btn btn-block" @click="doLogin">登 录</button>
        <small v-if="loginErr" class="hn-login-err">{{ loginErr }}</small>
        <a v-if="spaceLocked && spaces.length" href="/" @click.prevent="switchSpace('')" style="text-align:center;font-size:12.5px;color:var(--primary)">
          ← 返回公开主导航
        </a>
      </div>
    </div>

    <!-- ============ 正常前台导航 ============ -->
    <template v-else>
      <!-- 移动端抽屉遮罩 -->
      <div v-if="sideOpen" class="bs-drawer-mask" @click="sideOpen = false"></div>

      <!-- ====== 1. 顶部栏（按主题呈现不同形态） ====== -->
      <!-- 1a. 赛博终端 HUD 遥测状态栏 -->
      <header v-if="theme === 'cyber'" class="cy-hud">
        <div class="cy-hud-left">
          <button class="bs-mobile-btn cy-menu-btn" @click="sideOpen = true" aria-label="打开分类">
            <i class="fa fa-bars"></i>
          </button>
          <span class="cy-dot"></span>
          <span class="cy-brand">{{ displayTitle }}</span>
          <span class="cy-tag">NODES:{{ links.length }}</span>
          <div v-if="spaces.length > 1" class="sp-pills sp-cyber">
            <button
              v-for="sp in spaces"
              :key="sp.id"
              class="sp-pill"
              :class="{ active: currentSpace?.id === sp.id }"
              @click="switchSpace(sp.slug)"
            >
              <i v-if="spIcon(sp)" :class="spIcon(sp)"></i>
              <span>{{ sp.name }}</span>
            </button>
          </div>
        </div>
        <div class="cy-hud-center">
          <ClockWidget mode="time" class="cy-time" />
          <span class="cy-sep">|</span>
          <ClockWidget mode="date" class="cy-date" />
          <span v-if="lunarText" class="cy-lunar">[{{ lunarText }}]</span>
        </div>
        <div class="cy-hud-right">
          <span class="cy-wx" @click="loadWeather(true)" title="点击刷新天气">
            <template v-if="weather">{{ weather.icon }} {{ weather.city }} {{ weather.temp }} · {{ weather.text }}</template>
            <template v-else>WX: N/A</template>
          </span>
          <a v-if="loggedIn" href="/admin.html" class="cy-btn">ADMIN</a>
          <button v-if="!loggedIn" class="cy-btn" @click="showLogin = true">LOGIN</button>
          <button v-else class="cy-btn cy-btn-dim" @click="doLogout">EXIT</button>
        </div>
      </header>

      <!-- 1b. 暗夜指挥台 / 薄荷杂志流 / 樱花浮坞 / 极简新标签页 顶部导航栏 -->
      <header v-else-if="['dark','mint','sakura','sou'].includes(theme)" class="hn-topbar">
        <div class="hn-topbar-inner">
          <div class="hn-topbar-brand">
            <button v-if="theme === 'mint'" class="bs-mobile-btn mint-menu-btn" @click="sideOpen = true" aria-label="打开目录">
              <i class="fa fa-bars"></i>
            </button>
            <img v-if="site.logo" :src="site.logo" class="bs-brand-img" alt="" @error="site.logo = ''" />
            <div v-else class="bs-brand-icon">{{ displayTitle.slice(0, 1) }}</div>
            <div class="bs-brand-info">
              <div class="bs-logo">{{ displayTitle }}</div>
              <div v-if="displaySubtitle" class="bs-subtitle">{{ displaySubtitle }}</div>
            </div>
          </div>

          <!-- 顶栏多空间切换器（精致分段轨道） -->
          <div v-if="spaces.length > 1" class="sp-seg sp-top">
            <button
              v-for="sp in spaces"
              :key="sp.id"
              class="sp-seg-item"
              :class="{ active: currentSpace?.id === sp.id }"
              @click="switchSpace(sp.slug)"
            >
              <i v-if="spIcon(sp)" :class="spIcon(sp)"></i>
              <span>{{ sp.name }}</span>
              <em v-if="sp.property === 1" title="私有空间">🔒</em>
            </button>
          </div>

          <!-- 薄荷杂志流：顶栏内嵌搜索框 -->
          <div v-if="theme === 'mint'" class="mint-top-search">
            <select v-model="engine" class="mint-eng-sel">
              <option v-for="eng in ENGINE_LIST" :key="eng.id" :value="eng.id">{{ eng.label }}</option>
            </select>
            <input
              ref="searchInput"
              v-model="keyword"
              type="text"
              :placeholder="`搜索书签或回车用${engineName}搜索…`"
              @keyup.enter="search"
            />
            <button v-if="keyword" class="bs-search-clear" @click="keyword = ''">✕</button>
            <button class="mint-search-btn" @click="search"><i class="fa fa-search"></i></button>
          </div>

          <!-- 暗夜指挥台 / 极简新标签页：顶栏实时状态胶囊 -->
          <div v-if="['dark','sou'].includes(theme)" class="hn-topbar-status">
            <span class="status-pill"><i class="fa fa-clock-o"></i> <ClockWidget mode="time" /></span>
            <span class="status-pill hide-sm"><ClockWidget mode="compact" :lunar-text="lunarText" /></span>
            <span class="status-pill clickable" @click="loadWeather(true)" title="点击刷新">
              <template v-if="weather">{{ weather.icon }} {{ weather.city }} {{ weather.temp }}</template>
              <template v-else>🌦️ 天气</template>
            </span>
          </div>

          <!-- 右侧操作区 -->
          <div class="hn-topbar-actions">
            <a v-if="loggedIn" href="/admin.html" class="top-act-btn primary"><i class="fa fa-cog"></i> <span>后台</span></a>
            <button v-if="!loggedIn" class="top-act-btn" @click="showLogin = true"><i class="fa fa-user"></i> <span>登录</span></button>
            <button v-else class="top-act-btn" @click="doLogout"><i class="fa fa-sign-out"></i> <span>退出</span></button>
          </div>
        </div>
      </header>

      <!-- 1c. 暖阳画廊：全幅渐变大横幅 Header + 跨界悬浮挂件 -->
      <header v-else-if="theme === 'sunset'" class="sun-hero" :style="bannerStyle">
        <div class="sun-hero-bar">
          <div class="hn-topbar-brand">
            <img v-if="site.logo" :src="site.logo" class="bs-brand-img" alt="" @error="site.logo = ''" />
            <div v-else class="bs-brand-icon">{{ displayTitle.slice(0, 1) }}</div>
            <div class="bs-brand-info">
              <div class="sun-logo">{{ displayTitle }}</div>
              <div v-if="displaySubtitle" class="sun-sub">{{ displaySubtitle }}</div>
            </div>
          </div>

          <div v-if="spaces.length > 1" class="sp-seg sp-hero">
            <button
              v-for="sp in spaces"
              :key="sp.id"
              class="sp-seg-item"
              :class="{ active: currentSpace?.id === sp.id }"
              @click="switchSpace(sp.slug)"
            >
              <i v-if="spIcon(sp)" :class="spIcon(sp)"></i>
              <span>{{ sp.name }}</span>
            </button>
          </div>

          <div class="hn-topbar-actions">
            <a v-if="loggedIn" href="/admin.html" class="sun-btn"><i class="fa fa-cog"></i> 后台</a>
            <button v-if="!loggedIn" class="sun-btn" @click="showLogin = true"><i class="fa fa-user"></i> 登录</button>
            <button v-else class="sun-btn" @click="doLogout">退出</button>
          </div>
        </div>

        <div class="sun-hero-center">
          <h1 class="sun-headline">{{ displayTitle }}</h1>
          <p v-if="displayDesc" class="sun-desc">{{ displayDesc }}</p>
          <div class="bs-engines">
            <button
              v-for="eng in ENGINE_LIST"
              :key="eng.id"
              class="bs-engine-pill"
              :class="{ active: engine === eng.id }"
              @click="engine = eng.id"
            >{{ eng.label }}</button>
          </div>
          <div class="bs-search sun-search">
            <input
              ref="searchInput"
              v-model="keyword"
              type="text"
              :placeholder="engine === 'local' ? '搜索站内书签…' : `输入关键词，回车使用 ${engineName} 搜索…`"
              @keyup.enter="search"
            />
            <button v-if="keyword" class="bs-search-clear" @click="keyword = ''">✕</button>
            <span v-else class="bs-search-kbd">/</span>
            <button class="bs-search-go" @click="search"><i class="fa fa-search"></i> 搜索</button>
          </div>
        </div>

        <!-- 跨界悬浮时钟 + 天气条 -->
        <div class="sun-float-strip">
          <div class="sun-float-card">
            <div class="sun-fc-time"><ClockWidget mode="time" /></div>
            <div class="sun-fc-meta"><ClockWidget mode="sun" :lunar-text="lunarText" /></div>
          </div>
          <div class="sun-float-card clickable" @click="loadWeather(true)" title="点击刷新天气">
            <template v-if="weather">
              <div class="sun-fc-wx">{{ weather.icon }} {{ weather.temp }} <small>{{ weather.city }} · {{ weather.text }}</small></div>
              <div class="sun-fc-meta">💧 湿度 {{ weather.humidity }} · 💨 风力 {{ weather.wind }}</div>
            </template>
            <template v-else>
              <div class="sun-fc-wx">🌦️ {{ weatherLoading ? '加载中…' : '天气暂不可用' }}</div>
              <div class="sun-fc-meta">点击重试</div>
            </template>
          </div>
        </div>
      </header>

      <!-- ====== 2. 主体工作区 ====== -->
      <div class="hn-body">
        <!-- 2a. 左侧分类栏（白素经典 / 极光浮岛 / 赛博终端） -->
        <aside v-if="hasLeftSide" class="bs-side" :class="{ open: sideOpen }">
          <div v-if="theme !== 'cyber'" class="bs-side-top" @click.stop>
            <!-- 融合式工作区头部（点击展开空间浮层） -->
            <div
              class="bs-brand"
              :class="{ clickable: spaces.length > 1, open: spaceMenuOpen }"
              @click="spaces.length > 1 && (spaceMenuOpen = !spaceMenuOpen)"
            >
              <img v-if="site.logo && (!currentSpace || currentSpace.is_default === 1)" :src="site.logo" class="bs-brand-img" alt="" @error="site.logo = ''" />
              <div v-else class="bs-brand-icon">
                <i v-if="currentSpace && spIcon(currentSpace)" :class="spIcon(currentSpace)"></i>
                <template v-else>{{ displayTitle.slice(0, 1) }}</template>
              </div>
              <div class="bs-brand-info">
                <div class="bs-logo">{{ displayTitle }}</div>
                <div v-if="displaySubtitle" class="bs-subtitle">{{ displaySubtitle }}</div>
              </div>
              <span v-if="spaces.length > 1" class="bs-brand-caret" title="切换导航空间">
                <i class="fa fa-angle-down"></i>
              </span>
            </div>

            <!-- 空间下拉菜单浮层（支持任意数量空间 + 简介展示） -->
            <div v-if="spaceMenuOpen && spaces.length > 1" class="sp-dropdown">
              <div class="sp-dropdown-head">
                <span>切换导航空间</span>
                <em>{{ spaces.length }}</em>
              </div>
              <button
                v-for="sp in spaces"
                :key="sp.id"
                class="sp-dropdown-item"
                :class="{ active: currentSpace?.id === sp.id }"
                @click="switchSpace(sp.slug)"
              >
                <span class="sp-dd-ico"><i :class="spIcon(sp)"></i></span>
                <span class="sp-dd-text">
                  <strong>{{ sp.name }} <em v-if="sp.property === 1">🔒</em></strong>
                  <small>{{ sp.subtitle || (sp.is_default ? '/' : '/s/' + sp.slug) }}</small>
                </span>
                <i v-if="currentSpace?.id === sp.id" class="fa fa-check sp-dd-check"></i>
              </button>
              <a v-if="loggedIn" href="/admin.html" class="sp-dropdown-foot">
                <i class="fa fa-sliders"></i> 管理导航空间
              </a>
            </div>

            <!-- 2~4 个空间时展示单行等宽分段切换条（macOS 分段风格，绝不折行） -->
            <div v-if="spaces.length > 1 && spaces.length <= 4" class="sp-seg-track">
              <button
                v-for="sp in spaces"
                :key="sp.id"
                class="sp-seg-tab"
                :class="{ active: currentSpace?.id === sp.id }"
                :title="sp.name + (sp.subtitle ? ' · ' + sp.subtitle : '')"
                @click="switchSpace(sp.slug)"
              >
                <i v-if="spIcon(sp)" :class="spIcon(sp)"></i>
                <span>{{ sp.name }}</span>
              </button>
            </div>
          </div>

          <div v-else class="cy-side-head">
            <span>// CATEGORIES</span>
            <button class="cy-close-btn" @click="sideOpen = false">✕</button>
          </div>

          <!-- 赛博终端移动端空间切换条 -->
          <div v-if="theme === 'cyber' && spaces.length > 1" class="sp-seg-track cy-side-spaces">
            <button
              v-for="sp in spaces"
              :key="sp.id"
              class="sp-seg-tab"
              :class="{ active: currentSpace?.id === sp.id }"
              @click="switchSpace(sp.slug)"
            >
              <span>{{ sp.name }}</span>
            </button>
          </div>

          <nav class="bs-cats">
            <a :class="{ active: selCat === 0 }" @click="selectCat(0)">
              <span class="bs-cat-ico"><i class="fa fa-th-large"></i></span>
              <span class="bs-cat-name">全部网站</span>
              <span class="bs-cat-count">{{ links.length }}</span>
            </a>
            <template v-for="p in catTree" :key="p.id">
              <a :class="{ active: selCat === p.id }" @click="selectCat(p.id)">
                <span class="bs-cat-ico">
                  <i v-if="catIcon(p)" :class="catIcon(p)"></i>
                  <template v-else>{{ p.font_icon || '📁' }}</template>
                </span>
                <span class="bs-cat-name">{{ p.name }}</span>
                <em v-if="p.property === 1" class="bs-lock" title="私有分类">🔒</em>
                <span class="bs-cat-count">{{ catLinkCount(p) }}</span>
              </a>
              <a
                v-for="k in p.children"
                :key="k.id"
                class="bs-sub"
                :class="{ active: selCat === k.id }"
                @click="selectCat(k.id)"
              >
                <span class="bs-cat-ico">
                  <i v-if="catIcon(k)" :class="catIcon(k)"></i>
                  <template v-else>{{ k.font_icon || '📂' }}</template>
                </span>
                <span class="bs-cat-name">{{ k.name }}</span>
                <em v-if="k.property === 1" class="bs-lock" title="私有分类">🔒</em>
                <span class="bs-cat-count">{{ directCount(k.id) }}</span>
              </a>
            </template>
          </nav>

          <div v-if="theme !== 'cyber'" class="bs-side-bottom">
            <a v-if="loggedIn" href="/admin.html" class="bs-admin-entry">
              <i class="fa fa-cog"></i> 进入管理后台
            </a>
            <div class="bs-user">
              <div class="bs-avatar">{{ loggedIn ? loginUser.slice(0, 1).toUpperCase() : '游' }}</div>
              <div class="bs-user-text">
                <template v-if="!loggedIn">
                  <strong>访客模式</strong>
                  <small>登录查看私有书签</small>
                </template>
                <template v-else>
                  <strong>{{ loginUser }}</strong>
                  <small>管理员已登录</small>
                </template>
              </div>
              <a v-if="!loggedIn" class="bs-user-btn" @click.prevent="showLogin = true">登录</a>
              <a v-else class="bs-user-btn" @click.prevent="doLogout">退出</a>
            </div>
          </div>
        </aside>

        <!-- 2b. 中央主内容区 -->
        <main class="bs-main" @contextmenu="onBlankContextMenu($event)">
          <!-- 移动端顶栏（白素/极光，点击标题也可直切空间） -->
          <div v-if="['baisu','aurora'].includes(theme)" class="bs-mobile-bar" @click.stop>
            <button class="bs-mobile-btn" @click="sideOpen = true" aria-label="打开分类">
              <i class="fa fa-bars"></i>
            </button>
            <button
              class="bs-mobile-space-btn"
              @click="spaces.length > 1 && (mobileSpaceOpen = !mobileSpaceOpen)"
            >
              <i v-if="currentSpace && spIcon(currentSpace)" :class="spIcon(currentSpace)" style="color:var(--primary)"></i>
              <span>{{ displayTitle }}</span>
              <i v-if="spaces.length > 1" class="fa fa-angle-down" style="font-size:12px;opacity:.6"></i>
            </button>
            <a v-if="loggedIn" href="/admin.html" class="bs-mobile-btn" title="后台"><i class="fa fa-cog"></i></a>
            <button v-else class="bs-mobile-btn" @click="showLogin = true" title="登录"><i class="fa fa-user"></i></button>

            <div v-if="mobileSpaceOpen && spaces.length > 1" class="sp-dropdown sp-mobile-dd">
              <button
                v-for="sp in spaces"
                :key="sp.id"
                class="sp-dropdown-item"
                :class="{ active: currentSpace?.id === sp.id }"
                @click="switchSpace(sp.slug)"
              >
                <span class="sp-dd-ico"><i :class="spIcon(sp)"></i></span>
                <span class="sp-dd-text">
                  <strong>{{ sp.name }}</strong>
                  <small>{{ sp.subtitle || (sp.is_default ? '/' : '/s/' + sp.slug) }}</small>
                </span>
                <i v-if="currentSpace?.id === sp.id" class="fa fa-check sp-dd-check"></i>
              </button>
            </div>
          </div>

          <!-- 赛博终端：命令行风格搜索栏 -->
          <div v-if="theme === 'cyber'" class="cy-cli-box">
            <div class="cy-cli-engines">
              <button
                v-for="eng in ENGINE_LIST"
                :key="eng.id"
                class="cy-eng-tab"
                :class="{ active: engine === eng.id }"
                @click="engine = eng.id"
              >--{{ eng.id }}</button>
            </div>
            <div class="cy-cli-input-row">
              <span class="cy-prompt">root@{{ currentSpace?.slug || 'haonav' }}:~$</span>
              <input
                ref="searchInput"
                v-model="keyword"
                type="text"
                :placeholder="`query --engine=${engine} <keyword>`"
                @keyup.enter="search"
              />
              <button v-if="keyword" class="cy-btn cy-btn-dim" @click="keyword = ''">CLR</button>
              <button class="cy-btn" @click="search">EXEC</button>
            </div>
          </div>

          <!-- 樱花浮坞：不对称双栏 Hero -->
          <div v-else-if="theme === 'sakura'" class="sak-hero">
            <div class="sak-widgets">
              <ClockWidget mode="card" card-class="sak-clock" :lunar-text="lunarText" />
              <div class="bs-weather sak-weather" @click="loadWeather(true)" title="点击刷新">
                <template v-if="weather">
                  <div class="bs-weather-main"><span class="bs-weather-ico">{{ weather.icon }}</span> {{ weather.temp }}</div>
                  <div class="bs-weather-city">{{ weather.city }} · {{ weather.text }} · 💧{{ weather.humidity }}</div>
                </template>
                <template v-else>
                  <div class="bs-weather-city">🌦️ {{ weatherLoading ? '天气加载中…' : '点击重试天气' }}</div>
                </template>
              </div>
            </div>
            <div class="bs-banner sak-banner" :style="bannerStyle">
              <div class="bs-banner-inner">
                <div class="bs-engines">
                  <button
                    v-for="eng in ENGINE_LIST"
                    :key="eng.id"
                    class="bs-engine-pill"
                    :class="{ active: engine === eng.id }"
                    @click="engine = eng.id"
                  >{{ eng.label }}</button>
                </div>
                <div class="bs-search">
                  <input
                    ref="searchInput"
                    v-model="keyword"
                    type="text"
                    :placeholder="`回车使用 ${engineName} 搜索或实时过滤书签…`"
                    @keyup.enter="search"
                  />
                  <button v-if="keyword" class="bs-search-clear" @click="keyword = ''">✕</button>
                  <button class="bs-search-go" @click="search">搜索</button>
                </div>
              </div>
            </div>
          </div>

          <!-- 白素经典 / 极光浮岛：经典三联 Hero -->
          <div v-else-if="['baisu','aurora'].includes(theme)" class="bs-top">
            <div class="bs-banner" :style="bannerStyle">
              <div class="bs-banner-inner">
                <div class="bs-engines">
                  <button
                    v-for="eng in ENGINE_LIST"
                    :key="eng.id"
                    class="bs-engine-pill"
                    :class="{ active: engine === eng.id }"
                    @click="engine = eng.id"
                  >{{ eng.label }}</button>
                </div>
                <div class="bs-search">
                  <input
                    ref="searchInput"
                    v-model="keyword"
                    type="text"
                    :placeholder="engine === 'local' ? '搜索站内书签（标题 / 网址 / 描述）…' : `输入关键词，回车使用 ${engineName} 搜索…`"
                    @keyup.enter="search"
                  />
                  <button v-if="keyword" class="bs-search-clear" @click="keyword = ''" title="清空">✕</button>
                  <span v-else class="bs-search-kbd">/</span>
                  <button class="bs-search-go" @click="search"><i class="fa fa-search"></i> 搜索</button>
                </div>
              </div>
            </div>

            <div class="bs-widgets-pair">
              <ClockWidget mode="card" :lunar-text="lunarText" />

              <div class="bs-weather" @click="loadWeather(true)" title="点击刷新天气">
                <template v-if="weather">
                  <div class="bs-weather-main">
                    <span class="bs-weather-ico">{{ weather.icon }}</span>
                    <span>{{ weather.temp }}</span>
                  </div>
                  <div class="bs-weather-city">{{ weather.city }} · {{ weather.text }}</div>
                  <div class="bs-weather-sub">
                    <span>💧 {{ weather.humidity }}</span>
                    <span>💨 {{ weather.wind }}</span>
                  </div>
                </template>
                <template v-else-if="weatherLoading">
                  <div class="bs-weather-main">⏳</div>
                  <div class="bs-weather-city">天气加载中…</div>
                </template>
                <template v-else>
                  <div class="bs-weather-main">🌦️</div>
                  <div class="bs-weather-city">天气暂不可用</div>
                  <div class="bs-weather-sub">点击重试</div>
                </template>
              </div>
            </div>
          </div>

          <!-- 暗夜指挥台 / 极简新标签页：居中大搜索区 -->
          <div v-else-if="['dark','sou'].includes(theme)" class="zen-search-wrap">
            <h1 v-if="theme === 'sou'" class="zen-title">{{ displayTitle }}</h1>
            <div class="zen-engines">
              <button
                v-for="eng in ENGINE_LIST"
                :key="eng.id"
                class="zen-eng-btn"
                :class="{ active: engine === eng.id }"
                @click="engine = eng.id"
              >{{ eng.label }}</button>
            </div>
            <div class="bs-search zen-search-box">
              <input
                ref="searchInput"
                v-model="keyword"
                type="text"
                :placeholder="engine === 'local' ? '搜索站内书签…' : `输入关键词，回车使用 ${engineName} 搜索…`"
                @keyup.enter="search"
              />
              <button v-if="keyword" class="bs-search-clear" @click="keyword = ''">✕</button>
              <span v-else class="bs-search-kbd">/</span>
              <button class="bs-search-go" @click="search"><i class="fa fa-search"></i> 搜索</button>
            </div>
          </div>

          <!-- 横向分类导航条（暗夜 / 极简 / 暖阳 / 樱花） -->
          <nav v-if="hasHorizontalCats && categories.length" class="hn-cat-strip" :class="{ 'sak-dock': theme === 'sakura' }">
            <button class="cat-chip" :class="{ active: selCat === 0 }" @click="selectCat(0)">
              <i class="fa fa-th-large"></i>
              <span>全部</span>
              <em>{{ links.length }}</em>
            </button>
            <template v-for="p in catTree" :key="p.id">
              <button class="cat-chip" :class="{ active: selCat === p.id }" @click="selectCat(p.id)">
                <i v-if="catIcon(p)" :class="catIcon(p)"></i>
                <span v-else>{{ p.font_icon || '📁' }}</span>
                <span>{{ p.name }}</span>
                <em>{{ catLinkCount(p) }}</em>
              </button>
              <button
                v-for="k in p.children"
                :key="k.id"
                class="cat-chip sub"
                :class="{ active: selCat === k.id }"
                @click="selectCat(k.id)"
              >
                <span>{{ k.name }}</span>
              </button>
            </template>
          </nav>

          <!-- ====== 当前空间分类书签网格 ====== -->
          <section
            v-for="c in shownCategories"
            :id="'cat-' + c.id"
            :key="c.id"
            class="hn-cat"
            :style="{ containIntrinsicSize: `auto ${estimateCatHeight(c.id)}px` }"
            @contextmenu.stop="onCatContextMenu($event, c)"
          >
            <div class="hn-cat-head">
              <h2>
                <span class="bs-cat-ico">
                  <i v-if="catIcon(c)" :class="catIcon(c)"></i>
                  <template v-else>{{ c.font_icon || '📁' }}</template>
                </span>
                <span v-if="c.parentName" class="hn-cat-parent">{{ c.parentName }} /</span>
                <span>{{ c.name }}</span>
                <span v-if="c.property === 1" class="hn-cat-desc">🔒 私有分类</span>
                <span v-else-if="c.description" class="hn-cat-desc">{{ c.description }}</span>
              </h2>
              <span class="hn-cat-pill">{{ linksOf(c.id).length }} 项</span>
            </div>

            <div class="hn-grid">
              <div
                v-for="l in linksOf(c.id)"
                :key="l.id"
                class="hn-card-wrap"
                @contextmenu.prevent.stop="onCardContextMenu($event, l, c)"
              >
                <a
                  :href="l._href"
                  :target="l._multi ? undefined : '_blank'"
                  rel="noopener noreferrer"
                  class="hn-card"
                  :class="{ private: l.property === 1, top: l.topping === 1, 'has-multi': l._multi }"
                  @click="onCardClick($event, l)"
                >
                  <div class="hn-card-ico-box">
                    <div class="hn-card-monogram" :style="l._monoStyle">{{ l._monoText }}</div>
                    <img
                      v-if="l._icon"
                      :key="l._icon"
                      :src="l._icon"
                      :data-ikey="l._ikey"
                      alt=""
                      loading="lazy"
                      decoding="async"
                      referrerpolicy="no-referrer"
                      class="hn-card-img"
                      @load="onDomIconLoad"
                      @error="onDomIconError"
                    />
                  </div>
                  <div class="hn-card-text">
                    <div class="hn-card-name">
                      <span class="hn-card-title">{{ l.title }}</span>
                      <em v-if="l.topping === 1" title="置顶">顶</em>
                      <span v-if="l.property === 1" class="hn-private-star" title="私有书签（仅登录可见）">*</span>
                    </div>
                    <div class="hn-card-desc" :title="l.description || l.url">{{ l._desc }}</div>
                    <div v-if="theme === 'mint'" class="mint-card-host">
                      <i class="fa fa-link"></i> {{ l._host }}
                    </div>
                  </div>
                </a>

                <!-- 已登录时悬浮快捷编辑按钮 -->
                <button
                  v-if="loggedIn"
                  class="hn-card-edit"
                  title="快捷编辑此书签"
                  @click.stop="openQuickModal(l)"
                >
                  <i class="fa fa-pencil"></i>
                </button>
              </div>

              <div v-if="linksOf(c.id).length === 0" class="hn-empty">该分类暂无站点</div>
            </div>
          </section>

          <div v-if="shownCategories.length === 0 && booted && otherHits.length === 0" class="hn-empty hn-empty-big">
            {{ keyword ? `当前空间没有找到「${keyword}」，按回车可用 ${engineName} 搜索` : '该空间暂无数据，请登录后台添加书签' }}
          </div>

          <!-- ====== 跨空间搜索兜底结果 ====== -->
          <section v-if="kw && otherHits.length > 0" class="hn-cat global-hits">
            <div class="hn-cat-head">
              <h2>
                <span class="bs-cat-ico"><i class="fa fa-globe"></i></span>
                <span>其他空间中找到的相关书签</span>
              </h2>
              <span class="hn-cat-pill">{{ otherHits.length }} 项</span>
            </div>
            <div class="hn-grid">
              <div v-for="h in otherHits" :key="h.id" class="hn-card-wrap">
                <a :href="safeHref(h.url)" target="_blank" rel="noopener noreferrer" class="hn-card" @click="reportClick(h.id)">
                  <div class="hn-card-ico-box">
                    <div class="hn-card-monogram" :style="monogramStyle(h.title, h.url)">
                      {{ monogramText(h.title, h.url) }}
                    </div>
                    <img
                      v-if="iconOf(h)"
                      :key="iconOf(h)"
                      :src="iconOf(h)"
                      :data-ikey="iconCacheKey(h)"
                      alt=""
                      loading="lazy"
                      decoding="async"
                      referrerpolicy="no-referrer"
                      class="hn-card-img"
                      @load="onDomIconLoad"
                      @error="onDomIconError"
                    />
                  </div>
                  <div class="hn-card-text">
                    <div class="hn-card-name">
                      <span class="hn-card-title">{{ h.title }}</span>
                      <em class="em-space">{{ h.space_name }}</em>
                    </div>
                    <div class="hn-card-desc">{{ h.description || h.cat_name || hostname(h.url) }}</div>
                  </div>
                </a>
              </div>
            </div>
          </section>

          <footer v-if="site.footer" class="hn-footer">{{ site.footer }}</footer>
        </main>

        <!-- 2c. 右侧杂志栏（薄荷杂志流专属） -->
        <aside v-if="theme === 'mint'" class="mint-rail" :class="{ open: sideOpen }">
          <div class="mint-rail-head">
            <span>🌿 导航概览</span>
            <button class="mint-close-btn" @click="sideOpen = false">✕</button>
          </div>
          <ClockWidget mode="card" card-class="mint-widget" :lunar-text="lunarText" />
          <div class="bs-weather mint-widget" @click="loadWeather(true)" title="点击刷新天气">
            <template v-if="weather">
              <div class="bs-weather-main"><span class="bs-weather-ico">{{ weather.icon }}</span> {{ weather.temp }}</div>
              <div class="bs-weather-city">{{ weather.city }} · {{ weather.text }}</div>
              <div class="bs-weather-sub"><span>💧 {{ weather.humidity }}</span><span>💨 {{ weather.wind }}</span></div>
            </template>
            <template v-else>
              <div class="bs-weather-city">🌦️ {{ weatherLoading ? '加载中…' : '点击重试天气' }}</div>
            </template>
          </div>
          <div class="mint-toc-card">
            <div class="mint-toc-title">📂 分类目录</div>
            <nav class="bs-cats">
              <a :class="{ active: selCat === 0 }" @click="selectCat(0)">
                <span class="bs-cat-ico"><i class="fa fa-th-large"></i></span>
                <span class="bs-cat-name">全部网站</span>
                <span class="bs-cat-count">{{ links.length }}</span>
              </a>
              <template v-for="p in catTree" :key="p.id">
                <a :class="{ active: selCat === p.id }" @click="selectCat(p.id)">
                  <span class="bs-cat-ico"><i v-if="catIcon(p)" :class="catIcon(p)"></i><template v-else>{{ p.font_icon || '📁' }}</template></span>
                  <span class="bs-cat-name">{{ p.name }}</span>
                  <span class="bs-cat-count">{{ catLinkCount(p) }}</span>
                </a>
                <a v-for="k in p.children" :key="k.id" class="bs-sub" :class="{ active: selCat === k.id }" @click="selectCat(k.id)">
                  <span class="bs-cat-name">{{ k.name }}</span>
                  <span class="bs-cat-count">{{ directCount(k.id) }}</span>
                </a>
              </template>
            </nav>
          </div>
        </aside>
      </div>

      <!-- 右下浮动按钮（已登录时顶部增加快捷添加书签按钮） -->
      <div class="bs-fabs" @click.stop>
        <button
          v-if="loggedIn"
          class="bs-fab bs-fab-add"
          :title="`快捷添加书签到「${currentSpace?.name || '当前空间'}」`"
          @click="openQuickModal()"
        >
          <i class="fa fa-plus"></i>
        </button>
        <a v-if="loggedIn" href="/admin.html" class="bs-fab" title="管理后台"><i class="fa fa-cog"></i></a>
        <button v-else class="bs-fab" title="登录" @click="showLogin = true"><i class="fa fa-user"></i></button>
        <button class="bs-fab" title="回到顶部" @click="toTop"><i class="fa fa-arrow-up"></i></button>
      </div>

      <!-- ============ 多地址线路选择弹窗（点击多链接卡片自动弹出） ============ -->
      <div v-if="routeModalLink" class="hn-modal-mask" @click.self="routeModalLink = null">
        <div class="hn-modal hn-route-modal" @click.stop>
          <div class="hn-rm-head">
            <div class="hn-card-ico-box hn-rm-ico">
              <div class="hn-card-monogram" :style="monogramStyle(routeModalLink.title, routeModalLink.url)">
                {{ monogramText(routeModalLink.title, routeModalLink.url) }}
              </div>
              <img
                v-if="iconOf(routeModalLink)"
                :key="iconOf(routeModalLink)"
                :src="iconOf(routeModalLink)"
                :data-ikey="iconCacheKey(routeModalLink)"
                alt=""
                referrerpolicy="no-referrer"
                class="hn-card-img"
                @load="onDomIconLoad"
                @error="onDomIconError"
              />
            </div>
            <div class="hn-rm-title">
              <h3>
                {{ routeModalLink.title }}
                <em v-if="routeModalLink.topping === 1" class="hn-badge-sm">顶</em>
                <span v-if="routeModalLink.property === 1" class="hn-private-star" title="私有书签（仅登录可见）">*</span>
              </h3>
              <p>{{ routeModalLink.description || `共 ${routeModalLink.urls.length} 个可用访问线路，请自由选择打开` }}</p>
            </div>
            <button
              v-if="loggedIn"
              class="hn-rm-edit-btn"
              title="编辑此书签及线路"
              @click="editFromRouteModal"
            >
              <i class="fa fa-pencil"></i> 编辑
            </button>
            <button class="hn-rm-close" @click="routeModalLink = null" aria-label="关闭">✕</button>
          </div>

          <div class="hn-rm-list">
            <div v-for="(u, i) in routeModalLink.urls" :key="i" class="hn-rm-row">
              <a
                :href="safeHref(u.url)"
                target="_blank"
                rel="noopener noreferrer"
                class="hn-rm-link"
                @click="reportClick(routeModalLink.id)"
              >
                <span class="hn-rm-idx" :class="{ main: i === 0 }">{{ i === 0 ? '主' : i }}</span>
                <div class="hn-rm-info">
                  <div class="hn-rm-label">
                    <strong>{{ u.label || (i === 0 ? '主地址' : '备用线路 ' + i) }}</strong>
                    <span class="hn-net-tag" :class="isIntranetUrl(u.url) ? 'lan' : 'wan'">
                      {{ isIntranetUrl(u.url) ? '🏠 内网' : '🌐 公网' }}
                    </span>
                  </div>
                  <div class="hn-rm-url" :title="u.url">{{ u.url }}</div>
                </div>
                <span class="hn-rm-go">打开 <i class="fa fa-external-link"></i></span>
              </a>
              <button
                class="hn-rm-copy"
                :title="'复制 ' + u.url"
                @click="copyRouteUrl(u.url, i)"
              >
                <i :class="copiedIdx === i ? 'fa fa-check' : 'fa fa-copy'"></i>
              </button>
            </div>
          </div>
        </div>
      </div>

      <!-- ============ 前台快捷添加 / 编辑书签弹窗（当前空间） ============ -->
      <div v-if="quickLink" class="hn-modal-mask" @click.self="quickLink = null">
        <div class="hn-modal hn-quick-modal" @click.stop>
          <div class="hn-qm-head">
            <div>
              <h3>{{ quickLink.id ? '编辑书签' : '快捷添加书签' }}</h3>
              <span class="hn-qm-space">
                <i :class="spIcon(currentSpace || {})"></i>
                当前空间：<b>{{ currentSpace?.name || '主导航' }}</b>
              </span>
            </div>
            <button class="hn-rm-close" @click="quickLink = null" aria-label="关闭">✕</button>
          </div>

          <div class="hn-qm-body">
            <!-- URL + 自动抓取标题 -->
            <div class="hn-qm-row full">
              <label>主网址（支持公网或内网地址，贴入后可点右侧自动识别标题）</label>
              <div class="hn-qm-url-bar">
                <input
                  v-model="quickLink.urls[0].url"
                  type="url"
                  placeholder="https://example.com 或 http://192.168.x.x:8080"
                  @blur="autoSuggestTitle"
                />
                <button
                  type="button"
                  class="btn btn-ghost btn-sm"
                  :disabled="fetchingMeta"
                  @click="fetchPageMeta"
                >
                  {{ fetchingMeta ? '识别中…' : '✨ 抓取标题' }}
                </button>
              </div>
            </div>

            <div class="hn-qm-grid">
              <div class="hn-qm-row">
                <label>书签名称 *</label>
                <input v-model="quickLink.title" placeholder="如：PVE 控制台 / GitHub" />
              </div>
              <div class="hn-qm-row">
                <label>所属分类 *</label>
                <select v-model.number="quickLink.fid">
                  <option v-for="c in orderedCategories" :key="c.id" :value="c.id">
                    {{ c.fid ? '　└ ' + c.name : c.name }}
                  </option>
                </select>
              </div>
              <div class="hn-qm-row full">
                <label>简短描述</label>
                <input v-model="quickLink.description" placeholder="一句话说明用途（可选）" />
              </div>
              <div class="hn-qm-row">
                <label>可见性</label>
                <select v-model.number="quickLink.property">
                  <option :value="0">🌐 公开</option>
                  <option :value="1">🔒 私有（仅登录可见）</option>
                  <option :value="2">👁 隐藏（仅后台可见）</option>
                </select>
              </div>
              <div class="hn-qm-row">
                <label>自定义图标 URL（留空自动取图标或按名称生成）</label>
                <input v-model="quickLink.iconurl" placeholder="留空自动生成彩色文字徽标或获取 favicon" />
              </div>
            </div>

            <!-- 备用线路列表 -->
            <div class="hn-qm-routes">
              <div class="hn-qm-routes-head">
                <span>多线路地址（添加备用/内网/外网地址后，点击卡片将弹出选择框）</span>
                <button
                  v-if="quickLink.urls.length < 20"
                  type="button"
                  class="btn btn-ghost btn-sm"
                  @click="quickLink.urls.push({ url: 'https://', label: '备用' + quickLink.urls.length, weight: 0, primary: false })"
                >
                  ＋ 添加线路
                </button>
              </div>
              <div v-for="(u, i) in quickLink.urls" :key="i" class="hn-qm-route-item">
                <span class="hn-rm-idx" :class="{ main: i === 0 }">{{ i === 0 ? '主' : i }}</span>
                <input v-model="u.label" placeholder="如 内网/外网/备用" style="width:108px;flex:0 0 108px" />
                <input v-model="u.url" placeholder="http(s)://…" />
                <button v-if="i > 0" type="button" class="btn btn-danger btn-sm" @click="quickLink.urls.splice(i, 1)">✕</button>
                <span v-else style="width:32px;text-align:center;font-size:11px;color:var(--text-light)">主</span>
              </div>
            </div>

            <label class="hn-qm-chk">
              <input type="checkbox" v-model="quickLink.topping" :true-value="1" :false-value="0" />
              <span>置顶显示在本分类最前</span>
            </label>
          </div>

          <div class="hn-qm-foot">
            <button v-if="quickLink.id" type="button" class="btn btn-danger btn-sm" @click="deleteQuickLink">删除书签</button>
            <div style="margin-left:auto;display:flex;gap:8px">
              <button type="button" class="btn btn-ghost" @click="quickLink = null">取消</button>
              <button type="button" class="btn" :disabled="savingQuick" @click="saveQuickLink">
                {{ savingQuick ? '保存中…' : (quickLink.id ? '保存修改' : '立即添加') }}
              </button>
            </div>
          </div>
        </div>
      </div>

      <!-- ============ 自定义鼠标右键上下文菜单 ============ -->
      <div
        v-if="ctxMenu.show"
        class="hn-ctx-menu"
        :style="{ left: ctxMenu.x + 'px', top: ctxMenu.y + 'px' }"
        @click.stop
        @contextmenu.prevent
      >
        <!-- 卡片右键菜单 -->
        <template v-if="ctxMenu.type === 'link' && ctxMenu.link">
          <div class="hn-ctx-header">
            <span class="hn-ctx-title">{{ ctxMenu.link.title }}</span>
          </div>

          <button class="hn-ctx-item" @click="ctxVisit(false)">
            <i class="fa fa-external-link"></i>
            <span>{{ ctxMenu.link._multi ? `选择线路访问 (${ctxMenu.link.urls.length})` : '访问书签' }}</span>
          </button>
          <button v-if="ctxMenu.link._multi" class="hn-ctx-item" @click="ctxVisit(true)">
            <i class="fa fa-paper-plane-o"></i>
            <span>直接访问主地址</span>
          </button>
          <button class="hn-ctx-item" @click="ctxCopyUrl">
            <i class="fa fa-copy"></i>
            <span>复制网址</span>
          </button>

          <template v-if="loggedIn">
            <div class="hn-ctx-sep"></div>
            <button class="hn-ctx-item" @click="ctxAddInCat">
              <i class="fa fa-plus-circle"></i>
              <span>在此分类新增书签</span>
            </button>
            <button class="hn-ctx-item" @click="ctxEditLink">
              <i class="fa fa-pencil"></i>
              <span>编辑书签</span>
            </button>
            <button class="hn-ctx-item" @click="ctxToggleTopping">
              <i class="fa fa-thumb-tack"></i>
              <span>{{ ctxMenu.link.topping === 1 ? '取消置顶' : '置顶书签' }}</span>
            </button>
            <button class="hn-ctx-item" @click="ctxTogglePrivate">
              <i :class="ctxMenu.link.property === 1 ? 'fa fa-unlock' : 'fa fa-lock'"></i>
              <span>{{ ctxMenu.link.property === 1 ? '设为公开' : '设为私有' }}</span>
            </button>
            <div class="hn-ctx-sep"></div>
            <button class="hn-ctx-item danger" @click="ctxDeleteLink">
              <i class="fa fa-trash-o"></i>
              <span>删除书签</span>
            </button>
          </template>
        </template>

        <!-- 分类区块 / 空白区右键菜单（已登录） -->
        <template v-else-if="loggedIn">
          <div class="hn-ctx-header">
            <span class="hn-ctx-title">{{ ctxMenu.cat ? `分类 · ${ctxMenu.cat.name}` : `空间 · ${currentSpace?.name || '主导航'}` }}</span>
          </div>
          <button class="hn-ctx-item" @click="ctxAddInCat">
            <i class="fa fa-plus-circle"></i>
            <span>{{ ctxMenu.cat ? `在「${ctxMenu.cat.name}」新增书签` : '新增书签（当前空间）' }}</span>
          </button>
          <a href="/admin.html" class="hn-ctx-item" @click="closeCtxMenu">
            <i class="fa fa-cog"></i>
            <span>进入管理后台</span>
          </a>
        </template>
      </div>

      <!-- 前台登录浮层 -->
      <div v-if="showLogin" class="hn-login-mask" @click.self="showLogin = false">
        <div class="hn-login-box">
          <h3>管理员登录</h3>
          <p class="hn-login-sub">登录后可查看私有书签与私有空间</p>
          <input v-model="loginPass.user" type="text" placeholder="用户名" />
          <input v-model="loginPass.pass" type="password" placeholder="密码" @keyup.enter="doLogin" />
          <button class="btn btn-block" @click="doLogin">登 录</button>
          <small v-if="loginErr" class="hn-login-err">{{ loginErr }}</small>
        </div>
      </div>
    </template>
  </div>
</template>

<script setup>
import { ref, reactive, computed, watch, onMounted, onUnmounted } from 'vue'
import { api, setToken, getToken, probeAdmin } from './api.js'
import { resolveFaviconUrl, iconCacheKey, markIconMiss, clearIconMiss, monogramText, monogramStyle, isIntranetUrl } from './icons.js'
import ClockWidget from './ClockWidget.vue'

const booted = ref(false)
const spaceLocked = ref(false)
const site = ref({
  title: '开心导航',
  subtitle: '',
  logo: '',
  description: '',
  icon_api: 'https://favicon.im/{host}?larger=true',
  footer: '',
  theme: 'baisu',
  banner: '',
  weather_city: '上海',
  private: 0,
})
const spaces = ref([])
const currentSlug = ref('')
const categories = ref([])
const links = ref([])
const otherHits = ref([])
const keyword = ref('')
const engine = ref('baidu')
const selCat = ref(0)
const loggedIn = ref(false)
const loginUser = ref('')
const showLogin = ref(false)
const loginPass = ref({ user: '', pass: '' })
const loginErr = ref('')
const sideOpen = ref(false)
const spaceMenuOpen = ref(false)
const mobileSpaceOpen = ref(false)
const routeModalLink = ref(null)
const copiedIdx = ref(-1)
const quickLink = ref(null)
const fetchingMeta = ref(false)
const savingQuick = ref(false)
const ctxMenu = reactive({ show: false, x: 0, y: 0, type: 'blank', link: null, cat: null })
const toastMsg = ref({ text: '', ok: true })
let toastTimer = null
const searchInput = ref(null)

function showToast(text, ok = true) {
  toastMsg.value = { text, ok }
  if (toastTimer) clearTimeout(toastTimer)
  toastTimer = setTimeout(() => { toastMsg.value.text = '' }, 2800)
}

const weather = ref(null)
const weatherLoading = ref(true)
const lunarText = ref('')

// 解析当前 URL 中的空间标识（支持 /s/slug 与 ?u=slug 跳转）
function parseSlugFromUrl() {
  const m = window.location.pathname.match(/^\/s\/([^/]+)/i)
  if (m) return decodeURIComponent(m[1]).toLowerCase()
  const u = new URLSearchParams(window.location.search).get('u')
  if (u) {
    const slug = u.trim().toLowerCase()
    history.replaceState(null, '', '/s/' + encodeURIComponent(slug))
    return slug
  }
  return ''
}

const currentSpace = computed(() => {
  if (!spaces.value.length) return null
  if (currentSlug.value) {
    const hit = spaces.value.find((s) => s.slug.toLowerCase() === currentSlug.value)
    if (hit) return hit
  }
  return spaces.value.find((s) => s.is_default === 1) || spaces.value[0]
})

// 主题策略：空间单独覆盖 > 全站默认主题；前端严禁手动切换
const theme = computed(() => (currentSpace.value?.theme || site.value.theme || 'baisu'))
const hasLeftSide = computed(() => ['baisu', 'aurora', 'cyber'].includes(theme.value))
const hasHorizontalCats = computed(() => ['dark', 'sou', 'sunset', 'sakura'].includes(theme.value))

const displayTitle = computed(() => {
  const sp = currentSpace.value
  if (sp && sp.is_default !== 1 && sp.name) return sp.name
  return site.value.title || '开心导航'
})
const displaySubtitle = computed(() => {
  const sp = currentSpace.value
  if (sp && sp.is_default !== 1) return sp.subtitle || site.value.title
  return site.value.subtitle || ''
})
const displayDesc = computed(() => currentSpace.value?.description || site.value.description || displaySubtitle.value)

const bannerStyle = computed(() => {
  const b = currentSpace.value?.banner || site.value.banner
  return b ? { backgroundImage: `url("${b}")` } : {}
})

watch(theme, (t) => { document.documentElement.dataset.theme = t }, { immediate: true })

async function loadSpaceData(slug, preserveCat = false) {
  spaceLocked.value = false
  if (!preserveCat) selCat.value = 0
  routeModalLink.value = null
  const qs = slug ? `?space=${encodeURIComponent(slug)}` : ''
  const headers = { 'X-HaoNav-Token': getToken() }
  const [rc, rl] = await Promise.all([
    fetch('/api/categories' + qs, { headers, credentials: 'same-origin', cache: 'no-cache' }).then((r) => r.json()),
    fetch('/api/links' + qs, { headers, credentials: 'same-origin', cache: 'no-cache' }).then((r) => r.json()),
  ])
  if (rc.code === 403 || rl.code === 403) {
    spaceLocked.value = true
    categories.value = []
    links.value = []
    return
  }
  if (rc.code === 404 && slug) {
    // 未知空间自动回到默认空间
    currentSlug.value = ''
    history.replaceState(null, '', '/')
    return loadSpaceData('')
  }
  categories.value = rc.code === 0 ? (rc.data || []) : []
  links.value = rl.code === 0 ? (rl.data || []) : []
  if (selCat.value > 0 && !categories.value.some((c) => c.id === selCat.value)) {
    selCat.value = 0
  }
  document.title = displaySubtitle.value ? `${displayTitle.value} - ${displaySubtitle.value}` : displayTitle.value
  document.documentElement.dataset.theme = theme.value
}

async function switchSpace(slug) {
  sideOpen.value = false
  spaceMenuOpen.value = false
  mobileSpaceOpen.value = false
  keyword.value = ''
  otherHits.value = []
  const target = spaces.value.find((s) => s.slug === slug)
  const isDef = !slug || target?.is_default === 1
  const nextUrl = isDef ? '/' : `/s/${encodeURIComponent(slug)}`
  if (window.location.pathname !== nextUrl) history.pushState(null, '', nextUrl)
  currentSlug.value = isDef ? '' : slug
  await loadSpaceData(currentSlug.value)
  scrollTo({ top: 0, behavior: 'smooth' })
}

function selectCat(id) {
  selCat.value = id
  sideOpen.value = false
  scrollTo({ top: 0, behavior: 'smooth' })
}

function onGlobalClick() {
  if (spaceMenuOpen.value) spaceMenuOpen.value = false
  if (mobileSpaceOpen.value) mobileSpaceOpen.value = false
  if (ctxMenu.show) closeCtxMenu()
}

// ---- 鼠标右键上下文菜单 ----
function closeCtxMenu() {
  ctxMenu.show = false
  ctxMenu.link = null
  ctxMenu.cat = null
}

function toLinkPayload(l, patch = {}) {
  return {
    id: l.id,
    space_id: l.space_id || currentSpace.value?.id || 1,
    fid: l.fid,
    title: l.title,
    url: l.url,
    description: l.description || '',
    weight: l.weight || 0,
    property: l.property || 0,
    topping: l.topping || 0,
    iconurl: l.iconurl || '',
    urls: (l.urls || []).map((u) => ({ url: u.url, label: u.label || '', weight: u.weight || 0, primary: !!u.primary })),
    ...patch,
  }
}

function positionCtxMenu(e, estWidth, estHeight) {
  const pad = 10
  const vw = window.innerWidth
  const vh = window.innerHeight
  ctxMenu.x = Math.max(pad, Math.min(e.clientX, vw - estWidth - pad))
  ctxMenu.y = Math.max(pad, Math.min(e.clientY, vh - estHeight - pad))
}

function onCardContextMenu(e, l, c) {
  ctxMenu.type = 'link'
  ctxMenu.link = l
  ctxMenu.cat = c || null
  const estH = loggedIn.value ? (l._multi ? 338 : 304) : (l._multi ? 148 : 114)
  positionCtxMenu(e, 210, estH)
  ctxMenu.show = true
}

function onCatContextMenu(e, c) {
  if (!loggedIn.value) return
  if (['INPUT', 'TEXTAREA', 'SELECT'].includes(e.target?.tagName)) return
  e.preventDefault()
  ctxMenu.type = 'cat'
  ctxMenu.link = null
  ctxMenu.cat = c
  positionCtxMenu(e, 210, 124)
  ctxMenu.show = true
}

function onBlankContextMenu(e) {
  if (!loggedIn.value) return
  if (['INPUT', 'TEXTAREA', 'SELECT'].includes(e.target?.tagName)) return
  e.preventDefault()
  ctxMenu.type = 'blank'
  ctxMenu.link = null
  ctxMenu.cat = null
  positionCtxMenu(e, 210, 124)
  ctxMenu.show = true
}

function ctxVisit(forcePrimary) {
  const l = ctxMenu.link
  closeCtxMenu()
  if (!l) return
  if (!forcePrimary && l._multi) {
    openRouteModal(l)
    return
  }
  const target = safeHref((l.urls && l.urls.length > 0 ? l.urls[0].url : l.url) || '')
  if (target && target !== '#') {
    reportClick(l.id)
    window.open(target, '_blank', 'noopener,noreferrer')
  }
}

async function ctxCopyUrl() {
  const l = ctxMenu.link
  closeCtxMenu()
  if (!l) return
  const u = (l.urls && l.urls.length > 0 ? l.urls[0].url : l.url) || ''
  try {
    await navigator.clipboard.writeText(u)
    showToast('网址已复制到剪贴板')
  } catch {
    showToast('复制失败，请手动复制', false)
  }
}

function ctxAddInCat() {
  const targetFid = ctxMenu.cat?.id || ctxMenu.link?.fid || (selCat.value > 0 ? selCat.value : 0)
  closeCtxMenu()
  openQuickModal(null, targetFid)
}

function ctxEditLink() {
  const l = ctxMenu.link
  closeCtxMenu()
  if (l) openQuickModal(l)
}

async function ctxToggleTopping() {
  const l = ctxMenu.link
  closeCtxMenu()
  if (!l) return
  const next = l.topping === 1 ? 0 : 1
  try {
    await api.put('/api/admin/links/' + l.id, toLinkPayload(l, { topping: next }))
    await loadSpaceData(currentSlug.value, true)
    showToast(next === 1 ? '已置顶该书签' : '已取消置顶')
  } catch (e) { showToast(e.message || '操作失败', false) }
}

async function ctxTogglePrivate() {
  const l = ctxMenu.link
  closeCtxMenu()
  if (!l) return
  const next = l.property === 1 ? 0 : 1
  try {
    await api.put('/api/admin/links/' + l.id, toLinkPayload(l, { property: next }))
    await loadSpaceData(currentSlug.value, true)
    showToast(next === 1 ? '已设为私有（仅登录可见）' : '已设为公开')
  } catch (e) { showToast(e.message || '操作失败', false) }
}

async function ctxDeleteLink() {
  const l = ctxMenu.link
  closeCtxMenu()
  if (!l) return
  if (!confirm(`确定删除书签「${l.title}」（含全部备用地址）？`)) return
  try {
    await api.del('/api/admin/links/' + l.id)
    await loadSpaceData(currentSlug.value, true)
    showToast(`已删除「${l.title}」`)
  } catch (e) { showToast(e.message || '删除失败', false) }
}

function onCardClick(e, l) {
  if (l.urls && l.urls.length > 1) {
    e.preventDefault()
    openRouteModal(l)
  } else {
    reportClick(l.id)
  }
}

function openRouteModal(l) {
  copiedIdx.value = -1
  routeModalLink.value = l
}

function editFromRouteModal() {
  const target = routeModalLink.value
  routeModalLink.value = null
  if (target) openQuickModal(target)
}

async function copyRouteUrl(url, idx) {
  try {
    await navigator.clipboard.writeText(url)
    copiedIdx.value = idx
    showToast('网址已复制')
    setTimeout(() => { if (copiedIdx.value === idx) copiedIdx.value = -1 }, 1800)
  } catch {
    showToast('复制失败，请手动复制', false)
  }
}

function openQuickModal(l = null, presetFid = 0) {
  if (l) {
    quickLink.value = {
      ...l,
      space_id: l.space_id || currentSpace.value?.id || 1,
      urls: (l.urls && l.urls.length ? l.urls : [{ url: l.url, label: '主地址', weight: 0, primary: true }]).map((u) => ({ ...u })),
    }
  } else {
    const defaultFid = presetFid || (selCat.value > 0 ? selCat.value : (orderedCategories.value[0]?.id || 0))
    quickLink.value = {
      id: 0,
      space_id: currentSpace.value?.id || 1,
      fid: defaultFid,
      title: '',
      url: '',
      description: '',
      weight: 0,
      property: 0,
      topping: 0,
      iconurl: '',
      urls: [{ url: '', label: '主地址', weight: 0, primary: true }],
    }
  }
}

function autoSuggestTitle() {
  if (!quickLink.value || quickLink.value.title.trim()) return
  const raw = (quickLink.value.urls[0]?.url || '').trim()
  if (!raw) return
  try {
    const u = new URL(/^https?:\/\//i.test(raw) ? raw : 'https://' + raw)
    const clean = u.hostname.replace(/^www\./i, '')
    quickLink.value.title = clean.split('.')[0] || clean
  } catch {}
}

async function fetchPageMeta() {
  if (!quickLink.value) return
  let raw = (quickLink.value.urls[0]?.url || '').trim()
  if (!raw) return showToast('请先输入网址', false)
  if (!/^https?:\/\//i.test(raw)) {
    raw = 'https://' + raw
    quickLink.value.urls[0].url = raw
  }
  fetchingMeta.value = true
  try {
    const meta = await api.get('/api/admin/fetch-meta?url=' + encodeURIComponent(raw))
    if (meta?.title) quickLink.value.title = meta.title
    if (meta?.description && !quickLink.value.description) quickLink.value.description = meta.description
    showToast(meta?.title ? '已自动填充标题' : '未读取到网页标题，已按域名建议')
    if (!quickLink.value.title) autoSuggestTitle()
  } catch {
    autoSuggestTitle()
    showToast('内网或受限站点无法公网抓取，已按地址建议名称')
  } finally {
    fetchingMeta.value = false
  }
}

async function saveQuickLink() {
  const l = quickLink.value
  if (!l) return
  // 自动补全缺少协议头的 URL
  for (const u of l.urls) {
    const t = (u.url || '').trim()
    if (t && !/^https?:\/\//i.test(t)) u.url = 'https://' + t
  }
  l.url = (l.urls[0]?.url || '').trim()
  if (!l.title.trim()) return showToast('请输入书签名称', false)
  if (!l.url) return showToast('请输入主网址', false)
  if (!l.fid) return showToast('请先在后台为当前空间创建一个分类', false)

  savingQuick.value = true
  try {
    const payload = toLinkPayload(l)
    if (l.id) await api.put('/api/admin/links/' + l.id, payload)
    else await api.post('/api/admin/links', payload)
    clearIconMiss(iconCacheKey(payload))
    const editedId = l.id
    quickLink.value = null
    // 刷新当前空间数据，保留选中分类
    await loadSpaceData(currentSlug.value, true)
    showToast(editedId ? '书签已更新' : '书签已添加到当前空间')
  } catch (e) {
    showToast(e.message || '保存失败', false)
  } finally {
    savingQuick.value = false
  }
}

async function deleteQuickLink() {
  const l = quickLink.value
  if (!l?.id) return
  if (!confirm(`确定删除书签「${l.title}」（含全部备用地址）？`)) return
  try {
    await api.del('/api/admin/links/' + l.id)
    quickLink.value = null
    await loadSpaceData(currentSlug.value, true)
    showToast('已删除')
  } catch (e) {
    showToast(e.message || '删除失败', false)
  }
}

// 纯原生 DOM 控制图标显示与隐藏，失败域名写入本地 7 天负缓存，零 Vue 重渲染
// 注意：严禁调用 img.remove()！移除 Vue 托管的 v-if 节点会导致后续任意数据刷新时 patchBlockChildren 的 parentNode 为 null 从而让整个组件树更新崩溃
function onDomIconLoad(e) {
  const img = e.target
  if (!img) return
  if (img.naturalWidth <= 1 || img.naturalHeight <= 1) {
    if (img.dataset?.ikey) markIconMiss(img.dataset.ikey)
    img.classList.remove('loaded')
    img.style.display = 'none'
  } else {
    img.style.display = ''
    img.classList.add('loaded')
  }
}

function onDomIconError(e) {
  const img = e.target
  if (!img) return
  if (img.dataset?.ikey) markIconMiss(img.dataset.ikey)
  img.classList.remove('loaded')
  img.style.display = 'none'
}

function estimateCatHeight(cid) {
  const count = linksOf(cid).length
  if (count === 0) return 140
  return Math.ceil(count / 4) * 86 + 64
}

// 跨空间搜索（防抖）
let searchTimer = null
watch(keyword, (val) => {
  if (searchTimer) clearTimeout(searchTimer)
  const q = val.trim()
  if (!q || spaces.value.length <= 1) { otherHits.value = []; return }
  searchTimer = setTimeout(async () => {
    try {
      const ex = currentSpace.value?.id || 0
      otherHits.value = await api.get(`/api/search?kw=${encodeURIComponent(q)}&excludeSpace=${ex}`)
    } catch { otherHits.value = [] }
  }, 240)
})

// ---- 天气 ----
async function loadWeather(force = false) {
  weatherLoading.value = true
  try {
    const r = await fetch('/api/weather' + (force ? '?_=' + Date.now() : ''), {
      cache: force ? 'no-store' : 'default',
      credentials: 'same-origin',
    })
    const j = await r.json()
    weather.value = j.code === 0 ? j.data : null
  } catch { weather.value = null }
  weatherLoading.value = false
}

// ---- 登录/退出 ----
async function doLogin() {
  loginErr.value = ''
  try {
    const res = await fetch('/api/login', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      credentials: 'same-origin',
      body: JSON.stringify({ username: loginPass.value.user, password: loginPass.value.pass }),
    })
    const json = await res.json()
    if (json.code !== 0) { loginErr.value = json.msg; return }
    if (json.data?.token) setToken(json.data.token)
    location.reload()
  } catch {
    loginErr.value = '网络错误'
  }
}

async function doLogout() {
  await api.post('/api/logout').catch(() => {})
  setToken('')
  location.reload()
}

function toTop() { scrollTo({ top: 0, behavior: 'smooth' }) }

// ---- 搜索 ----
const ENGINE_LIST = [
  { id: 'baidu', label: '百度', url: 'https://www.baidu.com/s?wd=' },
  { id: 'bing', label: '必应', url: 'https://www.bing.com/search?q=' },
  { id: 'google', label: 'Google', url: 'https://www.google.com/search?q=' },
  { id: 'github', label: 'GitHub', url: 'https://github.com/search?q=' },
  { id: 'local', label: '仅搜站内', url: '' },
]
const engineName = computed(() => ENGINE_LIST.find((e) => e.id === engine.value)?.label || '百度')
const kw = computed(() => keyword.value.trim().toLowerCase())

const catTree = computed(() =>
  categories.value
    .filter((c) => !c.fid)
    .map((p) => ({
      ...p,
      children: categories.value.filter((c) => c.fid === p.id),
    })))

// 一次性预计算每条书签的展示模型（同源缓存图标/文字徽标/配色/搜索串/安全地址）
const preparedLinks = computed(() => {
  return links.value.map((l) => {
    const multi = !!(l.urls && l.urls.length > 1)
    const primary = (l.urls && l.urls.length > 0 ? l.urls[0].url : l.url) || ''
    const host = hostname(l.url)
    return {
      ...l,
      _multi: multi,
      _href: multi ? '#routes' : safeHref(primary),
      _host: host,
      _desc: l.description || host,
      _ikey: iconCacheKey(l),
      _icon: resolveFaviconUrl(l),
      _monoText: monogramText(l.title, l.url),
      _monoStyle: monogramStyle(l.title, l.url),
      _search: `${l.title} ${l.url} ${l.description || ''}`.toLowerCase(),
    }
  })
})

// O(1) 按分类索引书签
const allLinksByCat = computed(() => {
  const m = new Map()
  for (const l of preparedLinks.value) {
    let arr = m.get(l.fid)
    if (!arr) { arr = []; m.set(l.fid, arr) }
    arr.push(l)
  }
  return m
})

const filteredLinksByCat = computed(() => {
  if (!kw.value) return allLinksByCat.value
  const q = kw.value
  const m = new Map()
  for (const l of preparedLinks.value) {
    if (l._search.includes(q)) {
      let arr = m.get(l.fid)
      if (!arr) { arr = []; m.set(l.fid, arr) }
      arr.push(l)
    }
  }
  return m
})

function directCount(cid) {
  return allLinksByCat.value.get(cid)?.length || 0
}
function catLinkCount(p) {
  let total = directCount(p.id)
  for (const ch of p.children || []) total += directCount(ch.id)
  return total
}

// 与侧栏树完全一致的扁平展示顺序：每个一级分类紧跟其下全部二级子分类
const orderedCategories = computed(() => {
  const out = []
  const seen = new Set()
  for (const p of catTree.value) {
    out.push(p)
    seen.add(p.id)
    for (const ch of p.children) {
      out.push({ ...ch, parentName: p.name })
      seen.add(ch.id)
    }
  }
  for (const c of categories.value) {
    if (!seen.has(c.id)) out.push(c)
  }
  return out
})

const shownCategories = computed(() => {
  if (kw.value) return orderedCategories.value.filter((c) => (filteredLinksByCat.value.get(c.id)?.length || 0) > 0)
  if (selCat.value === 0) return orderedCategories.value
  return orderedCategories.value.filter((c) => c.id === selCat.value || c.fid === selCat.value)
})

function linksOf(fid) {
  return filteredLinksByCat.value.get(fid) || []
}

function safeHref(url) {
  return typeof url === 'string' && /^https?:\/\//i.test(url.trim()) ? url.trim() : '#'
}

function hostname(url) {
  try { return new URL(url).hostname } catch { return url }
}

function catIcon(c) {
  const v = (c.icon || '').trim()
  if (!v) return ''
  if (v.startsWith('layui-icon')) return 'layui-icon ' + v
  if (v.startsWith('fa-')) return 'fa ' + v
  return v
}
function spIcon(sp) {
  const v = (sp.icon || '').trim()
  if (!v) return 'fa fa-compass'
  if (v.startsWith('fa-')) return 'fa ' + v
  return v
}

function iconOf(l) {
  return resolveFaviconUrl(l)
}

function reportClick(id) {
  fetch('/api/click/' + id, { method: 'POST' }).catch(() => {})
}

function search() {
  if (!kw.value) return
  if (engine.value === 'local') {
    document.querySelector('.hn-card')?.scrollIntoView({ behavior: 'smooth', block: 'center' })
    return
  }
  const hit = links.value.some(
    (l) => l.title.toLowerCase().includes(kw.value) || l.url.toLowerCase().includes(kw.value))
  if (hit || otherHits.value.length > 0) {
    document.querySelector('.hn-card')?.scrollIntoView({ behavior: 'smooth', block: 'center' })
  } else {
    const target = ENGINE_LIST.find((e) => e.id === engine.value)
    if (target?.url) open(target.url + encodeURIComponent(keyword.value.trim()), '_blank')
  }
}

function onKeydown(e) {
  if (e.key === '/' && !['INPUT', 'TEXTAREA', 'SELECT'].includes(document.activeElement?.tagName)) {
    e.preventDefault()
    searchInput.value?.focus()
  } else if (e.key === 'Escape') {
    routeModalLink.value = null
    quickLink.value = null
    showLogin.value = false
    sideOpen.value = false
    spaceMenuOpen.value = false
    mobileSpaceOpen.value = false
    closeCtxMenu()
  }
}

function onPopstate() {
  currentSlug.value = parseSlugFromUrl()
  loadSpaceData(currentSlug.value)
}

function onWindowScroll() {
  if (ctxMenu.show) closeCtxMenu()
}

onMounted(async () => {
  window.addEventListener('keydown', onKeydown)
  window.addEventListener('popstate', onPopstate)
  window.addEventListener('scroll', onWindowScroll, { passive: true })
  window.addEventListener('resize', closeCtxMenu)
  window.addEventListener('blur', closeCtxMenu)
  currentSlug.value = parseSlugFromUrl()
  try {
    const auth = await probeAdmin()
    loggedIn.value = !!auth
    loginUser.value = auth?.username || ''

    const [s, sps] = await Promise.all([api.get('/api/site'), api.get('/api/spaces')])
    site.value = s
    spaces.value = sps

    if (!(s.private === 1 && !loggedIn.value)) {
      await loadSpaceData(currentSlug.value)
      loadWeather()
      api.get('/api/lunar').then((l) => { lunarText.value = l?.text || '' }).catch(() => {})
    }
    booted.value = true
  } catch (e) {
    booted.value = true
    console.error('初始化失败:', e)
  }
})

onUnmounted(() => {
  if (searchTimer) clearTimeout(searchTimer)
  if (toastTimer) clearTimeout(toastTimer)
  window.removeEventListener('keydown', onKeydown)
  window.removeEventListener('popstate', onPopstate)
  window.removeEventListener('scroll', onWindowScroll)
  window.removeEventListener('resize', closeCtxMenu)
  window.removeEventListener('blur', closeCtxMenu)
})
</script>
