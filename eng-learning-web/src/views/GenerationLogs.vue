<template>
  <div class="generation-logs-page">
    <header class="page-header">
      <div>
        <h1>生成日志</h1>
        <p>查看文章、练习、听力、写作和语音生成任务的执行状态与结果。</p>
      </div>
      <button class="btn primary" :disabled="loading" @click="fetchJobs(true)">
        <RefreshCw :size="18" :class="{ spinning: loading }" />
        <span>刷新</span>
      </button>
    </header>

    <section class="toolbar">
      <label>
        <span>状态</span>
        <select v-model="filters.status" @change="fetchJobs(true)">
          <option value="">全部</option>
          <option value="queued">排队中</option>
          <option value="running">生成中</option>
          <option value="succeeded">成功</option>
          <option value="failed">失败</option>
        </select>
      </label>

      <label>
        <span>类型</span>
        <select v-model="filters.jobType" @change="fetchJobs(true)">
          <option value="">全部</option>
          <option value="article_preview">文章预览</option>
          <option value="ai_practice">AI 练习</option>
          <option value="listening_practice">听力练习</option>
          <option value="writing_practice">作文练习</option>
          <option value="speech_audio">语音生成</option>
          <option value="word_ai_select">AI 选词</option>
          <option value="ai_model_test">AI Model Test</option>
          <option value="ai_practice_review">AI Practice Review</option>
          <option value="writing_evaluation">Writing Evaluation</option>
        </select>
      </label>

      <label class="limit-field">
        <span>数量</span>
        <select v-model.number="filters.limit" @change="fetchJobs(true)">
          <option :value="20">20</option>
          <option :value="50">50</option>
          <option :value="100">100</option>
        </select>
      </label>

      <div class="refresh-state" :class="{ active: hasActiveJobs }">
        <span></span>
        {{ hasActiveJobs ? '有任务进行中，自动刷新' : '当前无运行任务' }}
      </div>
    </section>

    <section class="logs-layout">
      <div class="jobs-panel">
        <div v-if="loading && jobs.length === 0" class="empty-state">
          <div class="loader-large"></div>
          <p>正在加载生成日志...</p>
        </div>

        <div v-else-if="jobs.length === 0" class="empty-state">
          <ClipboardList :size="44" />
          <h2>暂无生成日志</h2>
          <p>新的后台生成任务会显示在这里。</p>
        </div>

        <button
          v-for="job in jobs"
          v-else
          :key="job.jobId"
          class="job-row"
          :class="{ active: selectedJobId === job.jobId }"
          @click="openJob(job.jobId)"
        >
          <div class="job-main">
            <div class="job-title-line">
              <span class="status-badge" :class="job.status">{{ statusLabel(job.status) }}</span>
              <strong>{{ job.title || `任务 #${job.jobId}` }}</strong>
            </div>
            <div class="job-meta">
              <span>{{ typeLabel(job.jobType) }}</span>
              <span v-if="job.modelName" class="model-chip">{{ job.modelSourceName || 'Model' }} / {{ job.modelName }}</span>
              <span>#{{ job.jobId }}</span>
              <span>{{ formatDate(job.createdAt) }}</span>
              <span v-if="job.durationMs != null">{{ formatDuration(job.durationMs) }}</span>
            </div>
            <p v-if="job.errorMessage" class="error-line">{{ job.errorMessage }}</p>
          </div>
          <ChevronRight :size="18" />
        </button>
      </div>

      <aside class="detail-panel">
        <div v-if="!selectedDetail" class="empty-state">
          <ClipboardList :size="42" />
          <p>选择左侧任务查看详情。</p>
        </div>

        <div v-else class="detail-content">
          <div class="detail-header">
            <div>
              <div class="job-title-line">
                <span class="status-badge" :class="selectedDetail.status">{{ statusLabel(selectedDetail.status) }}</span>
                <h2>{{ selectedDetail.title || `任务 #${selectedDetail.jobId}` }}</h2>
              </div>
              <p>{{ typeLabel(selectedDetail.jobType) }} / #{{ selectedDetail.jobId }}</p>
            </div>
            <button class="icon-btn" :disabled="detailLoading" @click="openJob(selectedDetail.jobId)">
              <RefreshCw :size="18" :class="{ spinning: detailLoading }" />
            </button>
          </div>

          <div class="info-grid">
            <div><label>生成模型</label><span>{{ selectedDetail.modelName || '-' }}</span></div>
            <div><label>Provider</label><span>{{ selectedDetail.modelSourceName || selectedDetail.modelSourceId || '-' }}</span></div>
            <div><label>创建</label><span>{{ formatDate(selectedDetail.createdAt) }}</span></div>
            <div><label>开始</label><span>{{ selectedDetail.startedAt ? formatDate(selectedDetail.startedAt) : '-' }}</span></div>
            <div><label>完成</label><span>{{ selectedDetail.completedAt ? formatDate(selectedDetail.completedAt) : '-' }}</span></div>
            <div><label>耗时</label><span>{{ selectedDetail.durationMs != null ? formatDuration(selectedDetail.durationMs) : '-' }}</span></div>
          </div>

          <div v-if="selectedDetail.errorMessage" class="error-box">
            <AlertTriangle :size="18" />
            <span>{{ selectedDetail.errorMessage }}</span>
          </div>

          <div v-if="audioUrl" class="audio-box">
            <label>音频结果</label>
            <audio controls :src="audioUrl"></audio>
          </div>

          <div v-if="selectedDetail.resultResourceType || selectedDetail.resultResourceId" class="resource-box">
            <label>结果资源</label>
            <span>{{ selectedDetail.resultResourceType || '-' }} #{{ selectedDetail.resultResourceId || '-' }}</span>
          </div>

          <div class="json-section">
            <strong>请求内容</strong>
            <pre>{{ stringify(selectedDetail.requestPayload) }}</pre>
          </div>

          <div class="json-section">
            <strong>生成结果</strong>
            <pre>{{ stringify(selectedDetail.resultPayload) }}</pre>
          </div>
        </div>
      </aside>
    </section>
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted, onUnmounted, reactive, ref } from 'vue';
import api from '../api/client';
import type { GenerationJobDetail, GenerationJobSummary } from '../types/api';
import { AlertTriangle, ChevronRight, ClipboardList, RefreshCw } from 'lucide-vue-next';

const apiBaseUrl = import.meta.env.VITE_API_BASE_URL || 'http://localhost:5071';

const loading = ref(false);
const detailLoading = ref(false);
const jobs = ref<GenerationJobSummary[]>([]);
const selectedJobId = ref<number | null>(null);
const selectedDetail = ref<GenerationJobDetail | null>(null);
let refreshTimer: number | null = null;

const filters = reactive({
  status: '',
  jobType: '',
  limit: 50,
});

const hasActiveJobs = computed(() => jobs.value.some((job) => job.status === 'queued' || job.status === 'running'));

const audioUrl = computed(() => {
  const payload = selectedDetail.value?.resultPayload;
  if (!payload || typeof payload !== 'object') return '';

  const directUrl = readString(payload, 'audioUrl') || readString(payload, 'url');
  if (directUrl) return absoluteUrl(directUrl);

  const audio = readObject(payload, 'audio');
  const nestedUrl = audio ? readString(audio, 'audioUrl') || readString(audio, 'url') : '';
  return nestedUrl ? absoluteUrl(nestedUrl) : '';
});

const fetchJobs = async (selectFirst = false) => {
  loading.value = true;
  try {
    const params = new URLSearchParams();
    params.set('limit', String(filters.limit));
    if (filters.status) params.set('status', filters.status);
    if (filters.jobType) params.set('jobType', filters.jobType);

    jobs.value = await api.get<GenerationJobSummary[]>(`/api/generation-jobs?${params.toString()}`);
    const currentStillExists = jobs.value.some((job) => job.jobId === selectedJobId.value);
    if (selectFirst || !currentStillExists) {
      const first = jobs.value[0];
      if (first) {
        await openJob(first.jobId);
      } else {
        selectedJobId.value = null;
        selectedDetail.value = null;
      }
    } else if (selectedJobId.value && hasActiveJobs.value) {
      await openJob(selectedJobId.value, false);
    }
  } catch (err: any) {
    alert(err.message || err);
  } finally {
    loading.value = false;
  }
};

const openJob = async (jobId: number, showLoading = true) => {
  selectedJobId.value = jobId;
  if (showLoading) detailLoading.value = true;
  try {
    selectedDetail.value = await api.get<GenerationJobDetail>(`/api/generation-jobs/${jobId}`);
  } catch (err: any) {
    alert(err.message || err);
  } finally {
    detailLoading.value = false;
  }
};

const statusLabel = (status: string) => ({
  queued: '排队中',
  running: '生成中',
  succeeded: '成功',
  failed: '失败',
}[status] || status);

const typeLabel = (type: string) => ({
  article_preview: '文章预览',
  ai_practice: 'AI 练习',
  listening_practice: '听力练习',
  writing_practice: '作文练习',
  speech_audio: '语音生成',
  word_ai_select: 'AI 选词',
  ai_model_test: 'AI Model Test',
  ai_practice_review: 'AI Practice Review',
  writing_evaluation: 'Writing Evaluation',
}[type] || type);

const formatDate = (value?: string | null) => {
  if (!value) return '-';
  return new Date(value).toLocaleString();
};

const formatDuration = (durationMs: number) => {
  if (durationMs < 1000) return `${durationMs} ms`;
  const seconds = durationMs / 1000;
  if (seconds < 60) return `${seconds.toFixed(1)} s`;
  return `${Math.floor(seconds / 60)} m ${Math.round(seconds % 60)} s`;
};

const stringify = (value: unknown) => value == null ? '-' : JSON.stringify(value, null, 2);

const absoluteUrl = (url: string) => url.startsWith('http') ? url : `${apiBaseUrl}${url}`;

const readString = (source: object, key: string) => {
  const value = (source as Record<string, unknown>)[key];
  return typeof value === 'string' ? value : '';
};

const readObject = (source: object, key: string) => {
  const value = (source as Record<string, unknown>)[key];
  return value && typeof value === 'object' ? value as object : null;
};

onMounted(() => {
  fetchJobs(true);
  refreshTimer = window.setInterval(() => {
    if (hasActiveJobs.value) fetchJobs(false);
  }, 5000);
});

onUnmounted(() => {
  if (refreshTimer != null) window.clearInterval(refreshTimer);
});
</script>

<style scoped>
.generation-logs-page {
  display: flex;
  flex-direction: column;
  gap: var(--spacing-xl);
}

.page-header {
  display: flex;
  justify-content: space-between;
  align-items: flex-start;
  gap: var(--spacing-lg);
}

.page-header p {
  color: var(--text-muted);
  margin-top: 6px;
}

.toolbar,
.jobs-panel,
.detail-panel {
  background: var(--bg-card);
  border: 1px solid var(--border);
  border-radius: var(--radius-lg);
  box-shadow: var(--shadow-sm);
}

.toolbar {
  display: flex;
  flex-wrap: wrap;
  align-items: flex-end;
  gap: var(--spacing-lg);
  padding: var(--spacing-lg);
}

.toolbar label {
  display: flex;
  flex-direction: column;
  gap: 8px;
  min-width: 180px;
  font-weight: 600;
}

.toolbar select {
  padding: 10px 12px;
  border: 1px solid var(--border);
  border-radius: var(--radius-md);
  background: #fff;
}

.limit-field {
  min-width: 100px;
}

.refresh-state {
  margin-left: auto;
  display: flex;
  align-items: center;
  gap: 8px;
  color: var(--text-muted);
  font-weight: 600;
  padding-bottom: 10px;
}

.refresh-state span {
  width: 9px;
  height: 9px;
  border-radius: 50%;
  background: var(--text-light);
}

.refresh-state.active span {
  background: #16a34a;
}

.logs-layout {
  display: grid;
  grid-template-columns: minmax(320px, 0.9fr) minmax(420px, 1.1fr);
  gap: var(--spacing-lg);
  align-items: start;
}

.jobs-panel,
.detail-panel {
  min-height: 560px;
  overflow: hidden;
}

.job-row {
  width: 100%;
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: var(--spacing-md);
  padding: var(--spacing-lg);
  background: transparent;
  border-bottom: 1px solid var(--border);
  border-radius: 0;
  color: var(--text-main);
  text-align: left;
}

.job-row:hover,
.job-row.active {
  background: var(--primary-light);
}

.job-main {
  min-width: 0;
}

.job-title-line {
  display: flex;
  align-items: center;
  gap: 10px;
  min-width: 0;
}

.job-title-line strong,
.job-title-line h2 {
  white-space: nowrap;
  overflow: hidden;
  text-overflow: ellipsis;
}

.job-meta {
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
  margin-top: 8px;
  color: var(--text-light);
  font-size: 0.85rem;
}

.model-chip {
  max-width: 260px;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
  color: var(--primary);
}

.status-badge {
  flex-shrink: 0;
  padding: 4px 10px;
  border-radius: var(--radius-sm);
  font-size: 0.75rem;
  font-weight: 700;
  background: var(--bg-app);
  color: var(--text-muted);
}

.status-badge.queued { color: #b45309; background: #fffbeb; }
.status-badge.running { color: var(--primary); background: var(--primary-light); }
.status-badge.succeeded { color: #15803d; background: #f0fdf4; }
.status-badge.failed { color: var(--danger); background: #fef2f2; }

.error-line {
  color: var(--danger);
  margin-top: 8px;
}

.detail-panel {
  padding: var(--spacing-xl);
}

.detail-content {
  display: flex;
  flex-direction: column;
  gap: var(--spacing-lg);
}

.detail-header {
  display: flex;
  justify-content: space-between;
  gap: var(--spacing-md);
}

.detail-header p {
  margin-top: 6px;
  color: var(--text-muted);
}

.icon-btn {
  width: 40px;
  height: 40px;
  display: grid;
  place-items: center;
  border-radius: var(--radius-md);
  background: var(--bg-app);
  border: 1px solid var(--border);
}

.info-grid {
  display: grid;
  grid-template-columns: repeat(2, 1fr);
  gap: var(--spacing-md);
  padding: var(--spacing-lg);
  background: var(--bg-app);
  border-radius: var(--radius-md);
}

.info-grid div,
.audio-box,
.resource-box {
  display: flex;
  flex-direction: column;
  gap: 6px;
}

.info-grid label,
.audio-box label,
.resource-box label {
  color: var(--text-light);
  font-size: 0.8rem;
  font-weight: 700;
}

.error-box {
  display: flex;
  align-items: flex-start;
  gap: 10px;
  padding: var(--spacing-md);
  border-radius: var(--radius-md);
  background: #fef2f2;
  color: var(--danger);
}

.audio-box audio {
  width: 100%;
}

.json-section {
  display: flex;
  flex-direction: column;
  gap: 8px;
}

.json-section pre {
  max-height: 320px;
  overflow: auto;
  padding: var(--spacing-md);
  border-radius: var(--radius-md);
  background: #111827;
  color: #e5e7eb;
  font-size: 0.82rem;
  line-height: 1.5;
  white-space: pre-wrap;
  word-break: break-word;
}

.empty-state {
  min-height: 520px;
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: var(--spacing-md);
  color: var(--text-muted);
  text-align: center;
  padding: var(--spacing-xl);
}

.spinning {
  animation: spin 0.8s linear infinite;
}

@keyframes spin {
  to { transform: rotate(360deg); }
}

@media (max-width: 1000px) {
  .logs-layout {
    grid-template-columns: 1fr;
  }
}

@media (max-width: 640px) {
  .page-header,
  .toolbar {
    flex-direction: column;
    align-items: stretch;
  }

  .refresh-state {
    margin-left: 0;
    padding-bottom: 0;
  }

  .info-grid {
    grid-template-columns: 1fr;
  }
}
@media (max-width: 767px) {
  .generation-logs-page { gap: 14px; }
  .page-header { gap: 8px; flex-direction: column; align-items: stretch; }
  .page-header h1 { font-size: 1.3rem; line-height: 1.25; margin-bottom: 2px; }
  .page-header p { font-size: 0.82rem; }

  .toolbar {
    padding: 12px;
    gap: 10px;
    flex-direction: column;
    align-items: stretch;
  }
  .toolbar label { min-width: 0; gap: 6px; font-size: 0.85rem; }
  .toolbar select { padding: 8px 10px; }
  .limit-field { min-width: 0; }
  .refresh-state {
    margin-left: 0;
    padding-bottom: 0;
    font-size: 0.82rem;
  }

  .logs-layout {
    grid-template-columns: 1fr;
    gap: 12px;
  }
  .jobs-panel, .detail-panel {
    min-height: auto;
    border-radius: 14px;
  }
  .job-row {
    padding: 12px;
    gap: 10px;
  }
  .job-title-line { gap: 8px; }
  .job-meta {
    font-size: 0.78rem;
    gap: 6px;
    margin-top: 6px;
  }
  .status-badge { font-size: 0.68rem; padding: 3px 7px; }

  .detail-panel { padding: 14px; }
  .detail-content { gap: 12px; }
  .detail-header { gap: 8px; flex-wrap: wrap; }
  .icon-btn { width: 34px; height: 34px; }
  .icon-btn svg { width: 16px; height: 16px; }

  .info-grid {
    grid-template-columns: 1fr;
    gap: 8px;
    padding: 12px;
  }
  .info-grid label, .audio-box label, .resource-box label { font-size: 0.72rem; }
  .error-box { padding: 10px; font-size: 0.85rem; }
  .json-section pre {
    max-height: 240px;
    padding: 10px;
    font-size: 0.75rem;
  }
  .empty-state {
    min-height: 240px;
    padding: 18px;
  }
}
</style>
