<template>
  <div class="layout-container">
    <!-- Desktop Sidebar -->
    <aside class="sidebar" v-if="!isMobile">
      <div class="logo">
        <div class="logo-icon">E</div>
        <span>EngLearning</span>
      </div>
      
      <nav class="nav-links">
        <router-link to="/" class="nav-item">
          <LayoutDashboard :size="20" />
          <span>{{ $t('common.dashboard') }}</span>
        </router-link>
        <router-link to="/libraries" class="nav-item">
          <Library :size="20" />
          <span>{{ $t('common.library') }}</span>
        </router-link>
        <router-link to="/study" class="nav-item">
          <BookOpen :size="20" />
          <span>{{ $t('common.study') }}</span>
        </router-link>
        <router-link to="/exam" class="nav-item">
          <ClipboardCheck :size="20" />
          <span>{{ $t('common.exam') }}</span>
        </router-link>
        <router-link to="/listening" class="nav-item">
          <Headphones :size="20" />
          <span>听力训练</span>
        </router-link>
        <router-link to="/writing" class="nav-item">
          <PenLine :size="20" />
          <span>作文练习</span>
        </router-link>
        <router-link to="/generation-logs" class="nav-item">
          <ClipboardList :size="20" />
          <span>生成日志</span>
        </router-link>
        <router-link to="/settings" class="nav-item">
          <SlidersHorizontal :size="20" />
          <span>{{ $t('common.settings') }}</span>
        </router-link>
      </nav>

      <div class="user-section">
        <LanguageSwitcher class="sidebar-lang" />
        <div class="user-info">
          <div class="avatar">{{ userInitial }}</div>
          <div class="details">
            <p class="name">{{ auth.user?.displayName || auth.user?.username }}</p>
            <p class="role">Student</p>
          </div>
        </div>
        <button @click="handleLogout" class="logout-btn">
          <LogOut :size="18" />
          <span>Sign Out</span>
        </button>
      </div>
    </aside>

    <!-- Main Content Area -->
    <main class="main-content">
      <header class="mobile-header" v-if="isMobile">
        <div class="logo-small">E</div>
        <h1>{{ currentRouteName }}</h1>
        <div class="user-avatar-small">{{ userInitial }}</div>
      </header>
      
      <div class="page-container">
        <router-view v-slot="{ Component }">
          <transition name="fade" mode="out-in">
            <component :is="Component" />
          </transition>
        </router-view>
      </div>
    </main>

    <!-- Mobile Bottom Navigation -->
    <nav class="bottom-nav" v-if="isMobile">
      <router-link to="/" class="bottom-nav-item">
        <LayoutDashboard :size="24" />
        <span>Home</span>
      </router-link>
      <router-link to="/libraries" class="bottom-nav-item">
        <Library :size="24" />
        <span>Library</span>
      </router-link>
      <router-link to="/study" class="bottom-nav-item">
        <BookOpen :size="24" />
        <span>Study</span>
      </router-link>
      <router-link to="/exam" class="bottom-nav-item">
        <ClipboardCheck :size="24" />
        <span>{{ $t('common.exam') }}</span>
      </router-link>
      <router-link to="/listening" class="bottom-nav-item">
        <Headphones :size="24" />
        <span>Listen</span>
      </router-link>
      <router-link to="/writing" class="bottom-nav-item">
        <PenLine :size="24" />
        <span>Write</span>
      </router-link>
      <router-link to="/generation-logs" class="bottom-nav-item">
        <ClipboardList :size="24" />
        <span>Logs</span>
      </router-link>
      <router-link to="/settings" class="bottom-nav-item">
        <SlidersHorizontal :size="24" />
        <span>Settings</span>
      </router-link>
    </nav>
  </div>
</template>

<script setup lang="ts">
import { ref, onMounted, onUnmounted, computed } from 'vue';
import { useRoute, useRouter } from 'vue-router';
import { useAuthStore } from '../stores/auth';
import LanguageSwitcher from '../components/LanguageSwitcher.vue';
import { 
  LayoutDashboard, 
  Library, 
  BookOpen, 
  ClipboardCheck,
  ClipboardList,
  Headphones,
  PenLine,
  LogOut,
  SlidersHorizontal
} from 'lucide-vue-next';

const auth = useAuthStore();
const router = useRouter();
const route = useRoute();

const isMobile = ref(window.innerWidth < 768);

const updateBreakpoint = () => {
  isMobile.value = window.innerWidth < 768;
};

onMounted(() => {
  window.addEventListener('resize', updateBreakpoint);
});

onUnmounted(() => {
  window.removeEventListener('resize', updateBreakpoint);
});

const userInitial = computed(() => {
  return (auth.user?.displayName || auth.user?.username || 'U').charAt(0).toUpperCase();
});

const currentRouteName = computed(() => {
  return (route.name as string) || 'Learning';
});

const handleLogout = () => {
  auth.logout();
  router.push('/login');
};
</script>

<style scoped>
.layout-container {
  display: flex;
  min-height: 100vh;
}

/* Sidebar Styling */
.sidebar {
  width: var(--sidebar-width);
  background: var(--bg-card);
  border-right: 1px solid var(--border);
  display: flex;
  flex-direction: column;
  position: fixed;
  height: 100vh;
  padding: var(--spacing-lg);
  z-index: 50;
}

.logo {
  display: flex;
  align-items: center;
  gap: var(--spacing-sm);
  margin-bottom: var(--spacing-xl);
}

.logo-icon {
  background: var(--primary);
  color: white;
  width: 32px;
  height: 32px;
  border-radius: var(--radius-md);
  display: grid;
  place-items: center;
  font-weight: bold;
}

.logo span {
  font-size: 1.25rem;
  font-weight: 700;
  color: var(--text-main);
}

.nav-links {
  display: flex;
  flex-direction: column;
  gap: var(--spacing-xs);
  flex: 1;
}

.nav-item {
  display: flex;
  align-items: center;
  gap: var(--spacing-md);
  padding: var(--spacing-md);
  border-radius: var(--radius-md);
  color: var(--text-muted);
  font-weight: 500;
  transition: all 0.2s;
}

.nav-item:hover, .nav-item.router-link-active {
  background: var(--primary-light);
  color: var(--primary);
}

.user-section {
  margin-top: auto;
  border-top: 1px solid var(--border);
  padding-top: var(--spacing-lg);
}

.user-info {
  display: flex;
  align-items: center;
  gap: var(--spacing-md);
  margin-bottom: var(--spacing-md);
}

.avatar {
  width: 40px;
  height: 40px;
  background: var(--accent);
  color: white;
  border-radius: var(--radius-full);
  display: grid;
  place-items: center;
  font-weight: bold;
}

.details .name {
  font-weight: 600;
  font-size: 0.9rem;
}

.details .role {
  font-size: 0.75rem;
  color: var(--text-light);
}

.logout-btn {
  width: 100%;
  display: flex;
  align-items: center;
  justify-content: center;
  gap: var(--spacing-sm);
  padding: var(--spacing-sm);
  background: transparent;
  color: var(--danger);
  border: 1px solid var(--danger);
  border-radius: var(--radius-md);
}

.logout-btn:hover {
  background: var(--danger);
  color: white;
}

/* Main Content Styling */
.main-content {
  flex: 1;
  margin-left: var(--sidebar-width);
  min-height: 100vh;
  display: flex;
  flex-direction: column;
}

.page-container {
  padding: var(--spacing-xl);
  max-width: 1200px;
  margin: 0 auto;
  width: 100%;
}

/* Mobile Adjustments */
@media (max-width: 767px) {
  .main-content {
    margin-left: 0;
    margin-bottom: var(--bottom-nav-height);
  }
  
  .mobile-header {
    height: 64px;
    background: var(--bg-card);
    border-bottom: 1px solid var(--border);
    display: flex;
    align-items: center;
    justify-content: space-between;
    padding: 0 var(--spacing-lg);
    position: sticky;
    top: 0;
    z-index: 40;
  }
  
  .logo-small {
    background: var(--primary);
    color: white;
    width: 28px;
    height: 28px;
    border-radius: var(--radius-sm);
    display: grid;
    place-items: center;
    font-size: 0.8rem;
    font-weight: bold;
  }
  
  .mobile-header h1 {
    font-size: 1rem;
    font-weight: 600;
  }
  
  .user-avatar-small {
    width: 28px;
    height: 28px;
    background: var(--accent);
    color: white;
    border-radius: var(--radius-full);
    display: grid;
    place-items: center;
    font-size: 0.75rem;
    font-weight: bold;
  }
  
  .page-container {
    padding: var(--spacing-lg);
  }

  .bottom-nav {
    position: fixed;
    bottom: 0;
    left: 0;
    right: 0;
    height: var(--bottom-nav-height);
    background: var(--bg-card);
    border-top: 1px solid var(--border);
    display: flex;
    justify-content: space-around;
    align-items: center;
    z-index: 50;
  }
  
  .bottom-nav-item {
    display: flex;
    flex-direction: column;
    align-items: center;
    color: var(--text-light);
    gap: 4px;
    font-size: 0.7rem;
  }
  
  .bottom-nav-item.router-link-active {
    color: var(--primary);
  }
}

/* Page Transitions */
.fade-enter-active, .fade-leave-active {
  transition: opacity 0.2s, transform 0.2s;
}

.fade-enter-from, .fade-leave-to {
  opacity: 0;
  transform: translateY(10px);
}
</style>
