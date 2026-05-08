import { createRouter, createWebHistory } from 'vue-router';
import { useAuthStore } from '../stores/auth';
import MainLayout from '../layouts/MainLayout.vue';

const router = createRouter({
  history: createWebHistory(),
  routes: [
    {
      path: '/login',
      name: 'Login',
      component: () => import('../views/Login.vue'),
      meta: { guest: true }
    },
    {
      path: '/register',
      name: 'Register',
      component: () => import('../views/Register.vue'),
      meta: { guest: true }
    },
    {
      path: '/',
      component: MainLayout,
      children: [
        {
          path: '',
          name: 'Dashboard',
          component: () => import('../views/Dashboard.vue'),
        },
        {
          path: 'libraries',
          name: 'Libraries',
          component: () => import('../views/Libraries.vue'),
        },
        {
          path: 'study',
          name: 'Study',
          component: () => import('../views/Study.vue'),
        },
        {
          path: 'exam',
          name: 'Exam',
          component: () => import('../views/Exam.vue'),
        },
        {
          path: 'listening',
          name: 'Listening',
          component: () => import('../views/Listening.vue'),
        },
        {
          path: 'writing',
          name: 'Writing',
          component: () => import('../views/Writing.vue'),
        },
        {
          path: 'generation-logs',
          name: 'GenerationLogs',
          component: () => import('../views/GenerationLogs.vue'),
        },
        {
          path: 'settings',
          name: 'Settings',
          component: () => import('../views/AiSettings.vue'),
        }
      ],
      meta: { requiresAuth: true }
    }
  ]
});

router.beforeEach((to, _from, next) => {
  const auth = useAuthStore();
  
  if (to.meta.requiresAuth && !auth.isAuthenticated) {
    next('/login');
  } else if (to.meta.guest && auth.isAuthenticated) {
    next('/');
  } else {
    next();
  }
});

export default router;
