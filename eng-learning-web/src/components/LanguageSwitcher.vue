<template>
  <div class="lang-switcher">
    <div class="current-lang" @click="isOpen = !isOpen">
      <Languages :size="18" />
      <span>{{ currentLangName }}</span>
      <ChevronDown :size="14" :class="{ rotated: isOpen }" />
    </div>
    
    <transition name="slide-up">
      <div v-if="isOpen" class="lang-dropdown">
        <button 
          v-for="lang in languages" 
          :key="lang.code" 
          @click="changeLang(lang.code)"
          :class="{ active: locale === lang.code }"
        >
          <span class="flag">{{ lang.flag }}</span>
          <span class="name">{{ lang.name }}</span>
        </button>
      </div>
    </transition>
  </div>
</template>

<script setup lang="ts">
import { ref, computed, onMounted, onUnmounted } from 'vue';
import { useI18n } from 'vue-i18n';
import { Languages, ChevronDown } from 'lucide-vue-next';

const { locale } = useI18n();
const isOpen = ref(false);

const languages = [
  { code: 'zh', name: '简体中文', flag: '🇨🇳' },
  { code: 'en', name: 'English', flag: '🇺🇸' },
  { code: 'ja', name: '日本語', flag: '🇯🇵' },
  { code: 'ko', name: '한국어', flag: '🇰🇷' },
  { code: 'ru', name: 'Русский', flag: '🇷🇺' },
  { code: 'de', name: 'Deutsch', flag: '🇩🇪' },
  { code: 'fr', name: 'Français', flag: '🇫🇷' },
  { code: 'es', name: 'Español', flag: '🇪🇸' },
];

const currentLangName = computed(() => {
  return languages.find(l => l.code === locale.value)?.name || 'Language';
});

const changeLang = (code: string) => {
  locale.value = code;
  localStorage.setItem('lang', code);
  isOpen.value = false;
};

// 点击外部关闭
const closeDropdown = (e: MouseEvent) => {
  if (!(e.target as HTMLElement).closest('.lang-switcher')) {
    isOpen.value = false;
  }
};

onMounted(() => window.addEventListener('click', closeDropdown));
onUnmounted(() => window.removeEventListener('click', closeDropdown));
</script>

<style scoped>
.lang-switcher {
  position: relative;
  z-index: 100;
}

.current-lang {
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 8px 12px;
  background: var(--bg-input);
  border: 1px solid var(--border);
  border-radius: var(--radius-md);
  cursor: pointer;
  font-size: 0.85rem;
  font-weight: 600;
  transition: all 0.2s;
}

.current-lang:hover {
  border-color: var(--primary);
}

.rotated {
  transform: rotate(180deg);
}

.lang-dropdown {
  position: absolute;
  bottom: calc(100% + 8px); /* 默认向上弹出，适合侧边栏底部 */
  right: 0;
  background: var(--bg-card);
  border: 1px solid var(--border);
  border-radius: var(--radius-md);
  box-shadow: var(--shadow-lg);
  width: 160px;
  overflow: hidden;
  display: flex;
  flex-direction: column;
}

/* 如果在登录页，可能需要向下弹出 */
.auth-page .lang-dropdown {
  bottom: auto;
  top: calc(100% + 8px);
}

.lang-dropdown button {
  display: flex;
  align-items: center;
  gap: 12px;
  padding: 10px 16px;
  background: transparent;
  text-align: left;
  font-size: 0.9rem;
  transition: background 0.2s;
}

.lang-dropdown button:hover {
  background: var(--bg-input);
}

.lang-dropdown button.active {
  color: var(--primary);
  background: var(--primary-light);
  font-weight: 600;
}

.flag {
  font-size: 1.1rem;
}

.slide-up-enter-active, .slide-up-leave-active {
  transition: all 0.2s ease-out;
}

.slide-up-enter-from, .slide-up-leave-to {
  opacity: 0;
  transform: translateY(10px);
}
</style>
