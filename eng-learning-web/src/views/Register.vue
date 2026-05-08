<template>
  <div class="auth-page">
    <div class="auth-card fade-in">
      <div class="auth-header">
        <div class="logo-icon-large">E</div>
        <h1>{{ $t('common.createAccount') }}</h1>
        <p>{{ $t('study.subtitle') }}</p>
      </div>

      <form @submit.prevent="handleRegister" class="auth-form">
        <div class="form-group">
          <label for="username">{{ $t('common.username') }}</label>
          <div class="input-wrapper">
            <User :size="18" class="input-icon" />
            <input 
              v-model="form.username" 
              type="text" 
              id="username" 
              :placeholder="$t('common.username')" 
              required
              minlength="3"
              maxlength="64"
            >
          </div>
        </div>

        <div class="form-group">
          <label for="displayName">{{ $t('common.displayName') }}</label>
          <div class="input-wrapper">
            <UserCheck :size="18" class="input-icon" />
            <input 
              v-model="form.displayName" 
              type="text" 
              id="displayName" 
              :placeholder="$t('common.displayName')" 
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
              minlength="6"
            >
          </div>
        </div>

        <div class="form-group">
          <label for="confirmPassword">{{ $t('common.confirmPassword') }}</label>
          <div class="input-wrapper">
            <Lock :size="18" class="input-icon" />
            <input 
              v-model="form.confirmPassword" 
              type="password" 
              id="confirmPassword" 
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
          <span v-if="!loading">{{ $t('common.register') }}</span>
          <span v-else class="loader"></span>
        </button>
      </form>

      <div class="auth-footer">
        <p>{{ $t('common.login') }}? <router-link to="/login">{{ $t('common.login') }}</router-link></p>
      </div>
    </div>
  </div>
</template>

<script setup lang="ts">
import { ref, reactive } from 'vue';
import { useRouter } from 'vue-router';
import { useAuthStore } from '../stores/auth';
import { User, UserCheck, Lock, AlertCircle } from 'lucide-vue-next';

const auth = useAuthStore();
const router = useRouter();

const form = reactive({
  username: '',
  displayName: '',
  password: '',
  confirmPassword: ''
});

const loading = ref(false);
const error = ref('');

const handleRegister = async () => {
  if (form.password !== form.confirmPassword) {
    error.value = 'Passwords do not match';
    return;
  }

  loading.value = true;
  error.value = '';
  try {
    await auth.register({
      username: form.username,
      displayName: form.displayName,
      password: form.password
    });
    router.push('/');
  } catch (err: any) {
    error.value = err.message || 'Registration failed';
  } finally {
    loading.value = false;
  }
};
</script>

<style scoped>
.auth-page {
  min-height: 100vh;
  display: flex;
  align-items: center;
  justify-content: center;
  background: linear-gradient(135deg, var(--primary-light) 0%, #ffffff 100%);
  padding: var(--spacing-lg);
}

.auth-card {
  background: var(--bg-card);
  padding: var(--spacing-xl);
  border-radius: var(--radius-lg);
  box-shadow: var(--shadow-lg);
  width: 100%;
  max-width: 450px;
}

.auth-header {
  text-align: center;
  margin-bottom: var(--spacing-xl);
}

.logo-icon-large {
  background: var(--primary);
  color: white;
  width: 48px;
  height: 48px;
  border-radius: var(--radius-md);
  display: grid;
  place-items: center;
  font-weight: bold;
  font-size: 1.5rem;
  margin: 0 auto var(--spacing-md);
}

.auth-header h1 {
  font-size: 1.5rem;
  font-weight: 700;
  margin-bottom: var(--spacing-xs);
}

.auth-header p {
  color: var(--text-muted);
  font-size: 0.9rem;
}

.auth-form {
  display: flex;
  flex-direction: column;
  gap: var(--spacing-md);
}

.form-group {
  display: flex;
  flex-direction: column;
  gap: var(--spacing-xs);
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
}

.input-wrapper input {
  width: 100%;
  padding: 12px 12px 12px 44px;
  border-radius: var(--radius-md);
  background: var(--bg-input);
  border: 1px solid transparent;
  font-size: 0.95rem;
}

.input-wrapper input:focus {
  background: white;
  border-color: var(--primary);
  box-shadow: 0 0 0 4px var(--primary-light);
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
  padding: var(--spacing-md);
  border-radius: var(--radius-md);
  font-weight: 600;
  font-size: 1rem;
  margin-top: var(--spacing-sm);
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
}

.loader {
  width: 20px;
  height: 20px;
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
