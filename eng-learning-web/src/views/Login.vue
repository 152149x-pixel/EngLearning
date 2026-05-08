<template>
  <div class="auth-page">
    <div class="top-actions">
      <LanguageSwitcher />
    </div>
    <div class="auth-card fade-in">
      <div class="auth-header">
        <div class="logo-icon-large">E</div>
        <h1>{{ $t('common.welcome') }}</h1>
        <p>Enter your credentials to access your account</p>
      </div>

      <form @submit.prevent="handleLogin" class="auth-form">
        <div class="form-group">
          <label for="username">{{ $t('common.username') }}</label>
          <div class="input-wrapper">
            <User :size="18" class="input-icon" />
            <input 
              v-model="form.username" 
              type="text" 
              id="username" 
              placeholder="Your username" 
              required
            >
          </div>
        </div>

        <div class="form-group">
          <label for="password">{{ $t('common.password') }}</label>
          <div class="input-wrapper">
            <Lock :size="18" class="input-icon" />
            <input 
              v-model="form.password" 
              type="password" 
              id="password" 
              placeholder="••••••••" 
              required
            >
          </div>
        </div>

        <div v-if="error" class="error-msg">
          <AlertCircle :size="16" />
          <span>{{ error }}</span>
        </div>

        <button type="submit" :disabled="loading" class="submit-btn">
          <span v-if="!loading">{{ $t('common.login') }}</span>
          <span v-else class="loader"></span>
        </button>
      </form>

      <div class="auth-footer">
        <p>Don't have an account? <router-link to="/register">{{ $t('common.register') }}</router-link></p>
      </div>
    </div>
  </div>
</template>

<script setup lang="ts">
import { ref, reactive } from 'vue';
import { useRouter } from 'vue-router';
import { useAuthStore } from '../stores/auth';
import LanguageSwitcher from '../components/LanguageSwitcher.vue';
import { User, Lock, AlertCircle } from 'lucide-vue-next';

const auth = useAuthStore();
const router = useRouter();

const form = reactive({
  username: '',
  password: ''
});

const loading = ref(false);
const error = ref('');

const handleLogin = async () => {
  loading.value = true;
  error.value = '';
  try {
    await auth.login(form);
    router.push('/');
  } catch (err: any) {
    error.value = err.message || 'Login failed';
  } finally {
    loading.value = false;
  }
};
</script>

<style scoped>
/* 确保 auth-page 占据整个视口并正确居中 */
.auth-page {
  position: fixed;
  inset: 0;
  display: flex;
  align-items: center;
  justify-content: center;
  background: linear-gradient(135deg, var(--primary-light) 0%, #ffffff 100%);
  padding: var(--spacing-lg);
  overflow-y: auto;
}

.auth-card {
  background: var(--bg-card);
  padding: var(--spacing-xl);
  border-radius: var(--radius-lg);
  box-shadow: var(--shadow-lg);
  width: 100%;
  max-width: 400px;
  margin: auto; /* 保证在移动端小屏幕也能居中 */
}

.auth-header {
  text-align: center;
  margin-bottom: var(--spacing-xl);
}

.logo-icon-large {
  background: var(--primary);
  color: white;
  width: 56px;
  height: 56px;
  border-radius: var(--radius-md);
  display: grid;
  place-items: center;
  font-weight: bold;
  font-size: 1.75rem;
  margin: 0 auto var(--spacing-md);
}

.auth-header h1 {
  font-size: 1.5rem;
  font-weight: 700;
  margin-bottom: var(--spacing-xs);
  color: var(--text-main);
}

.auth-header p {
  color: var(--text-muted);
  font-size: 0.9rem;
}

.auth-form {
  display: flex;
  flex-direction: column;
  gap: var(--spacing-lg);
}

.form-group {
  display: flex;
  flex-direction: column;
  gap: var(--spacing-sm);
  text-align: left;
}

.form-group label {
  font-size: 0.85rem;
  font-weight: 600;
  color: var(--text-main);
}

.input-wrapper {
  position: relative;
  display: flex;
  align-items: center;
}

.input-icon {
  position: absolute;
  left: var(--spacing-md);
  color: var(--text-light);
  pointer-events: none;
}

.input-wrapper input {
  width: 100%;
  padding: 12px 12px 12px 44px;
  border-radius: var(--radius-md);
  background: var(--bg-input);
  border: 1px solid var(--border);
  font-size: 1rem;
  transition: all 0.2s;
}

.input-wrapper input:focus {
  background: white;
  border-color: var(--primary);
  box-shadow: 0 0 0 3px var(--primary-light);
  outline: none;
}

.error-msg {
  display: flex;
  align-items: center;
  gap: var(--spacing-sm);
  color: var(--danger);
  background: #fef2f2;
  padding: var(--spacing-sm) var(--spacing-md);
  border-radius: var(--radius-sm);
  font-size: 0.85rem;
}

.submit-btn {
  background: var(--primary);
  color: white;
  padding: 14px;
  border-radius: var(--radius-md);
  font-weight: 600;
  font-size: 1rem;
  border: none;
  cursor: pointer;
  transition: all 0.2s;
}

.submit-btn:hover:not(:disabled) {
  background: var(--primary-hover);
  transform: translateY(-1px);
}

.submit-btn:disabled {
  opacity: 0.7;
  cursor: not-allowed;
}

.auth-footer {
  margin-top: var(--spacing-xl);
  text-align: center;
  font-size: 0.9rem;
  color: var(--text-muted);
}

.auth-footer a {
  color: var(--primary);
  font-weight: 600;
  text-decoration: none;
}

.loader {
  width: 18px;
  height: 18px;
  border: 2px solid #ffffff;
  border-bottom-color: transparent;
  border-radius: 50%;
  display: inline-block;
  animation: rotation 1s linear infinite;
}

@keyframes rotation {
  0% { transform: rotate(0deg); }
  100% { transform: rotate(360deg); }
}
@media (max-width: 767px) {
  .auth-page { padding: 14px; }
  .auth-card {
    padding: 20px 16px;
    border-radius: 16px;
    max-width: 380px;
  }
  .auth-header { margin-bottom: 18px; }
  .logo-icon-large {
    width: 48px;
    height: 48px;
    font-size: 1.4rem;
    margin-bottom: 10px;
  }
  .auth-header h1 { font-size: 1.25rem; }
  .auth-header p { font-size: 0.85rem; }
  .auth-form { gap: 14px; }
  .form-group { gap: 6px; }
  .form-group label { font-size: 0.82rem; }
  .input-wrapper input {
    padding: 11px 11px 11px 40px;
    font-size: 0.95rem;
  }
  .input-icon { left: 12px; }
  .submit-btn { padding: 12px; font-size: 0.95rem; }
  .auth-footer { margin-top: 18px; font-size: 0.85rem; }
}
</style>
