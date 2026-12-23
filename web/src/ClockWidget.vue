<template>
  <!-- 极简 inline 文本模式（用于暗夜顶栏 / 极简顶栏 / 暖阳浮条 / 赛博 HUD） -->
  <span v-if="mode === 'time'" class="cw-time">{{ timeStr }}</span>
  <span v-else-if="mode === 'date'">{{ dateStr }} {{ weekStr }}</span>
  <span v-else-if="mode === 'compact'">{{ dateStr }} {{ lunarText ? '· ' + lunarText : '' }}</span>
  <span v-else-if="mode === 'sun'">{{ dateStr }} · {{ weekStr }} <span v-if="lunarText">· {{ lunarText }}</span></span>
  <!-- 完整时钟卡片模式（用于白素 / 极光 / 薄荷 / 樱花） -->
  <div v-else class="bs-clock" :class="cardClass">
    <div class="bs-clock-time">{{ timeStr }}</div>
    <div class="bs-clock-date">
      <div>{{ dateStr }} · {{ weekStr }}</div>
      <span v-if="lunarText" class="bs-clock-lunar">{{ lunarText }}</span>
    </div>
  </div>
</template>

<script setup>
import { ref, onMounted, onUnmounted } from 'vue'

defineProps({
  mode: { type: String, default: 'card' }, // card | time | date | compact | sun
  lunarText: { type: String, default: '' },
  cardClass: { type: String, default: '' },
})

const WEEKS = ['日', '一', '二', '三', '四', '五', '六']
const timeStr = ref('')
const dateStr = ref('')
const weekStr = ref('')
let timer = null

function tick() {
  const n = new Date()
  const p = (x) => String(x).padStart(2, '0')
  timeStr.value = `${p(n.getHours())}:${p(n.getMinutes())}:${p(n.getSeconds())}`
  const d = `${n.getFullYear()} 年 ${n.getMonth() + 1} 月 ${n.getDate()} 日`
  if (dateStr.value !== d) {
    dateStr.value = d
    weekStr.value = '星期' + WEEKS[n.getDay()]
  }
}

onMounted(() => {
  tick()
  timer = setInterval(tick, 1000)
})
onUnmounted(() => { if (timer) clearInterval(timer) })
</script>
