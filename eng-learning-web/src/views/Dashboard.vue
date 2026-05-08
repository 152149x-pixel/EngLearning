<template>
  <div class="dashboard-page">
    <header class="page-header">
      <div>
        <h1>{{ $t('common.welcome') }}, {{ auth.user?.displayName || auth.user?.username }}!</h1>
        <p>{{ $t('dashboard.progressSubtitle') }}</p>
      </div>
      <div class="date-display">
        <Calendar :size="20" />
        <span>{{ todayStr }}</span>
      </div>
    </header>

    <div v-if="loading" class="loading-state">
      <div class="loader-large"></div>
      <p>{{ $t('common.loading') }}</p>
    </div>

    <div v-else-if="error" class="error-state">
      <AlertCircle :size="48" />
      <p>{{ error }}</p>
      <button @click="fetchStats" class="retry-btn">{{ $t('common.retry') }}</button>
    </div>

    <div v-else class="stats-grid">
      <!-- Overview Cards -->
      <div class="stats-card highlight">
        <div class="card-icon streak">
          <Flame :size="24" />
        </div>
        <div class="card-content">
          <h3>{{ $t('dashboard.streak') }}</h3>
          <p class="stat-value">{{ stats?.currentStreakDays }} <span>{{ $t('dashboard.days') }}</span></p>
          <div class="progress-bar-container">
            <div class="progress-bar" :style="{ width: '100%' }"></div>
          </div>
          <p class="stat-footer">{{ $t('dashboard.keepItUp') }}</p>
        </div>
      </div>

      <div class="stats-card">
        <div class="card-icon words">
          <Book :size="24" />
        </div>
        <div class="card-content">
          <h3>{{ $t('dashboard.wordsDrawn') }}</h3>
          <p class="stat-value">{{ stats?.todayDrawnWords }}</p>
          <div class="progress-bar-container">
            <div class="progress-bar" :style="{ width: Math.min((stats?.todayDrawnWords || 0) / 20 * 100, 100) + '%' }"></div>
          </div>
          <p class="stat-footer">{{ stats?.todayDrawnWords || 0 }} / 20 {{ $t('dashboard.dailyGoal') }}</p>
        </div>
      </div>

      <div class="stats-card">
        <div class="card-icon articles">
          <FileText :size="24" />
        </div>
        <div class="card-content">
          <h3>{{ $t('dashboard.articlesGen') }}</h3>
          <p class="stat-value">{{ stats?.todayGeneratedArticles }}</p>
          <div class="progress-bar-container">
            <div class="progress-bar" :style="{ width: Math.min((stats?.todayGeneratedArticles || 0) / 2 * 100, 100) + '%' }"></div>
          </div>
          <p class="stat-footer">{{ stats?.todayGeneratedArticles || 0 }} / 2 {{ $t('dashboard.dailyGoal') }}</p>
        </div>
      </div>

      <div class="stats-card">
        <div class="card-icon score">
          <Trophy :size="24" />
        </div>
        <div class="card-content">
          <h3>{{ $t('dashboard.examScore') }}</h3>
          <p class="stat-value">{{ stats?.todayAverageExamScore || 0 }}<span>%</span></p>
          <div class="progress-bar-container">
            <div class="progress-bar" :style="{ width: (stats?.todayAverageExamScore || 0) + '%' }"></div>
          </div>
          <p class="stat-footer">{{ stats?.todayCompletedExams || 0 }} {{ $t('dashboard.examsCompleted') }}</p>
        </div>
      </div>

      <!-- Activity Chart (Simplified CSS-based) -->
      <div class="chart-card">
        <h3>{{ $t('dashboard.activity') }}</h3>
        <div class="activity-chart">
          <div v-for="day in last7Days" :key="day.day" class="chart-column">
            <div class="bar-group">
              <div class="bar words" :style="{ height: (day.drawnWords / maxDrawnWords * 100) + '%' }" :title="$t('common.words') + ': ' + day.drawnWords"></div>
              <div class="bar articles" :style="{ height: (day.generatedArticles * 20) + '%' }" :title="$t('common.articles') + ': ' + day.generatedArticles"></div>
            </div>
            <span class="day-label">{{ formatDay(day.day) }}</span>
          </div>
        </div>
        <div class="chart-legend">
          <div class="legend-item"><span class="dot words"></span> {{ $t('common.words') }}</div>
          <div class="legend-item"><span class="dot articles"></span> {{ $t('common.articles') }}</div>
        </div>
      </div>

      <!-- Quick Actions -->
      <div class="actions-card">
        <h3>{{ $t('common.quickActions') }}</h3>
        <div class="action-buttons">
          <router-link to="/libraries" class="action-btn">
            <Library :size="20" />
            <span>{{ $t('library.drawBtn') }}</span>
          </router-link>
          <router-link to="/study" class="action-btn">
            <Sparkles :size="20" />
            <span>{{ $t('study.generateBtn') }}</span>
          </router-link>
          <router-link to="/exam" class="action-btn primary">
            <ClipboardCheck :size="20" />
            <span>{{ $t('exam.startBtn') }}</span>
          </router-link>
        </div>
      </div>
    </div>
  </div>
</template>

<script setup lang="ts">
import { ref, onMounted, computed } from 'vue';
import { useAuthStore } from '../stores/auth';
import api from '../api/client';
import type { DailyStudyRecord, DailyStudyStats } from '../types/api';
import { 
  Flame, 
  Book, 
  FileText, 
  Trophy, 
  Calendar, 
  AlertCircle,
  Library,
  Sparkles,
  ClipboardCheck
} from 'lucide-vue-next';

const auth = useAuthStore();
const loading = ref(true);
const error = ref('');
const stats = ref<DailyStudyStats | null>(null);

const todayStr = computed(() => {
  return new Date().toLocaleDateString('en-US', { 
    weekday: 'long', 
    year: 'numeric', 
    month: 'long', 
    day: 'numeric' 
  });
});

const fetchStats = async () => {
  loading.value = true;
  error.value = '';
  try {
    const data = await api.get<DailyStudyStats>('/api/stats/daily?days=7');
    stats.value = data;
  } catch (err: any) {
    error.value = err.message || 'Failed to fetch stats';
  } finally {
    loading.value = false;
  }
};

const last7Days = computed(() => {
  if (!stats.value?.days) return [];
  return [...stats.value.days].reverse();
});

const maxDrawnWords = computed(() => {
  if (!stats.value?.days) return 20;
  const max = Math.max(...stats.value.days.map((d: DailyStudyRecord) => d.drawnWords), 20);
  return max;
});

const formatDay = (dateStr: string) => {
  const date = new Date(dateStr);
  return date.toLocaleDateString('en-US', { weekday: 'short' });
};

onMounted(fetchStats);
</script>

<style scoped>
.dashboard-page {
  display: flex;
  flex-direction: column;
  gap: var(--spacing-xl);
}

.page-header {
  display: flex;
  justify-content: space-between;
  align-items: center;
}

.page-header h1 {
  font-size: 1.8rem;
  font-weight: 700;
  margin-bottom: 4px;
}

.page-header p {
  color: var(--text-muted);
}

.date-display {
  display: flex;
  align-items: center;
  gap: var(--spacing-sm);
  background: white;
  padding: var(--spacing-sm) var(--spacing-md);
  border-radius: var(--radius-md);
  box-shadow: var(--shadow-sm);
  color: var(--text-main);
  font-weight: 500;
  font-size: 0.9rem;
}

.loading-state, .error-state {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  padding: 100px 0;
  gap: var(--spacing-md);
}

.loader-large {
  width: 48px;
  height: 48px;
  border: 4px solid var(--primary-light);
  border-bottom-color: var(--primary);
  border-radius: 50%;
  animation: rotation 1s linear infinite;
}

.retry-btn {
  background: var(--primary);
  color: white;
  padding: var(--spacing-sm) var(--spacing-lg);
  border-radius: var(--radius-md);
  margin-top: var(--spacing-md);
}

.stats-grid {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(240px, 1fr));
  gap: var(--spacing-lg);
}

.stats-card {
  background: var(--bg-card);
  padding: var(--spacing-lg);
  border-radius: var(--radius-lg);
  box-shadow: var(--shadow-sm);
  display: flex;
  gap: var(--spacing-md);
  transition: transform 0.2s;
}

.stats-card:hover {
  transform: translateY(-4px);
  box-shadow: var(--shadow-md);
}

.card-icon {
  width: 48px;
  height: 48px;
  border-radius: var(--radius-md);
  display: grid;
  place-items: center;
}

.card-icon.streak { background: #fff7ed; color: #f97316; }
.card-icon.words { background: #f0f9ff; color: #0ea5e9; }
.card-icon.articles { background: #fdf2f8; color: #db2777; }
.card-icon.score { background: #f0fdf4; color: #16a34a; }

.card-content {
  flex: 1;
}

.card-content h3 {
  font-size: 0.85rem;
  font-weight: 600;
  color: var(--text-muted);
  margin-bottom: var(--spacing-xs);
}

.stat-value {
  font-size: 1.5rem;
  font-weight: 700;
  color: var(--text-main);
  margin-bottom: var(--spacing-sm);
}

.stat-value span {
  font-size: 0.9rem;
  color: var(--text-muted);
  margin-left: 4px;
}

.progress-bar-container {
  height: 6px;
  background: var(--bg-app);
  border-radius: var(--radius-full);
  overflow: hidden;
  margin-bottom: var(--spacing-xs);
}

.progress-bar {
  height: 100%;
  background: var(--primary);
  border-radius: var(--radius-full);
}

.stats-card:nth-child(1) .progress-bar { background: #f97316; }
.stats-card:nth-child(2) .progress-bar { background: #0ea5e9; }
.stats-card:nth-child(3) .progress-bar { background: #db2777; }
.stats-card:nth-child(4) .progress-bar { background: #16a34a; }

.stat-footer {
  font-size: 0.75rem;
  color: var(--text-light);
}

.chart-card, .actions-card {
  background: var(--bg-card);
  padding: var(--spacing-lg);
  border-radius: var(--radius-lg);
  box-shadow: var(--shadow-sm);
  grid-column: span 2;
}

@media (max-width: 768px) {
  .chart-card, .actions-card {
    grid-column: span 1;
  }
}

.chart-card h3, .actions-card h3 {
  font-size: 1.1rem;
  font-weight: 600;
  margin-bottom: var(--spacing-lg);
}

.activity-chart {
  display: flex;
  align-items: flex-end;
  justify-content: space-between;
  height: 200px;
  padding: 0 var(--spacing-md);
  gap: var(--spacing-md);
}

.chart-column {
  flex: 1;
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: var(--spacing-sm);
}

.bar-group {
  width: 100%;
  height: 160px;
  display: flex;
  align-items: flex-end;
  justify-content: center;
  gap: 4px;
}

.bar {
  width: 12px;
  border-radius: 4px 4px 0 0;
  min-height: 4px;
  transition: height 0.3s ease;
}

.bar.words { background: #0ea5e9; }
.bar.articles { background: #db2777; }

.day-label {
  font-size: 0.75rem;
  color: var(--text-muted);
}

.chart-legend {
  display: flex;
  justify-content: center;
  gap: var(--spacing-lg);
  margin-top: var(--spacing-md);
}

.legend-item {
  display: flex;
  align-items: center;
  gap: var(--spacing-xs);
  font-size: 0.8rem;
  color: var(--text-muted);
}

.dot {
  width: 8px;
  height: 8px;
  border-radius: 50%;
}

.dot.words { background: #0ea5e9; }
.dot.articles { background: #db2777; }

.action-buttons {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(150px, 1fr));
  gap: var(--spacing-md);
}

.action-btn {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: var(--spacing-sm);
  padding: var(--spacing-lg);
  background: var(--bg-app);
  border-radius: var(--radius-md);
  color: var(--text-main);
  font-weight: 600;
  transition: all 0.2s;
}

.action-btn:hover {
  background: white;
  box-shadow: var(--shadow-md);
  transform: translateY(-2px);
  color: var(--primary);
}

.action-btn.primary {
  background: var(--primary-light);
  color: var(--primary);
}

.action-btn.primary:hover {
  background: var(--primary);
  color: white;
}

@keyframes rotation {
  0% { transform: rotate(0deg); }
  100% { transform: rotate(360deg); }
}
@media (max-width: 767px) {
  .dashboard-page { gap: 14px; }
  .page-header { gap: 8px; flex-wrap: wrap; }
  .page-header h1 { font-size: 1.25rem; line-height: 1.25; }
  .page-header p { font-size: 0.85rem; }
  .date-display {
    padding: 6px 10px;
    font-size: 0.75rem;
    border-radius: 10px;
  }
  .date-display svg { width: 14px; height: 14px; }
  .loading-state, .error-state { padding: 48px 0; }
  .stats-grid {
    grid-template-columns: repeat(2, 1fr);
    gap: 10px;
  }
  .stats-card {
    padding: 12px;
    gap: 10px;
    border-radius: 14px;
  }
  .card-icon {
    width: 36px;
    height: 36px;
  }
  .card-icon svg { width: 18px; height: 18px; }
  .card-content h3 { font-size: 0.7rem; }
  .stat-value { font-size: 1.15rem; margin-bottom: 6px; }
  .stat-value span { font-size: 0.75rem; }
  .stat-footer { font-size: 0.65rem; }
  .progress-bar-container { height: 4px; }
  .chart-card, .actions-card {
    grid-column: span 2;
    padding: 14px;
    border-radius: 14px;
  }
  .chart-card h3, .actions-card h3 {
    font-size: 0.95rem;
    margin-bottom: 12px;
  }
  .activity-chart {
    height: 140px;
    padding: 0 4px;
    gap: 6px;
  }
  .bar-group { height: 110px; }
  .bar { width: 8px; }
  .day-label { font-size: 0.65rem; }
  .chart-legend { gap: 14px; margin-top: 10px; }
  .legend-item { font-size: 0.7rem; }
  .action-buttons {
    grid-template-columns: repeat(3, 1fr);
    gap: 8px;
  }
  .action-btn {
    padding: 10px 6px;
    font-size: 0.78rem;
    gap: 4px;
    border-radius: 10px;
  }
  .action-btn svg { width: 16px; height: 16px; }
}

@media (max-width: 380px) {
  .stats-grid { grid-template-columns: 1fr 1fr; }
  .stats-card { padding: 10px; gap: 8px; }
  .stat-value { font-size: 1rem; }
}
</style>
