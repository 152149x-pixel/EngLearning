<template>
  <div class="writing-page">
    <header class="page-header">
      <div>
        <h1>作文练习</h1>
        <p>设置作文题目或让 AI 出题，生成范文和分析；写完后由 AI 评分并标出错误。</p>
      </div>
      <button v-if="viewMode !== 'generate'" class="btn primary" @click="startNew">
        <Sparkles :size="18" />
        <span>生成作文题</span>
      </button>
    </header>

    <section v-if="viewMode === 'generate'" class="panel">
      <form @submit.prevent="generatePractice">
        <div class="form-grid">
          <label class="field wide">
            <span>作文题目</span>
            <textarea v-model.trim="form.prompt" rows="3" placeholder="可留空，让 AI 根据主题和难度自动生成题目"></textarea>
          </label>
          <label class="field">
            <span>主题</span>
            <input v-model.trim="form.topic" type="text" placeholder="例如 campus life, technology">
          </label>
          <label class="field">
            <span>体裁</span>
            <select v-model="form.genre">
              <option value="school exam essay">考试作文</option>
              <option value="opinion essay">观点议论文</option>
              <option value="email">邮件</option>
              <option value="story">故事</option>
              <option value="report">报告</option>
              <option value="practical writing">应用文</option>
            </select>
          </label>
          <label class="field">
            <span>难度</span>
            <select v-model.number="form.difficultyLevel">
              <option :value="1">基础</option>
              <option :value="2">初级</option>
              <option :value="3">中级</option>
              <option :value="4">高级</option>
            </select>
          </label>
          <label class="field">
            <span>目标词数</span>
            <input v-model.number="form.wordCount" type="number" min="50" max="500">
          </label>
        </div>

        <div class="actions">
          <button type="button" class="btn secondary" @click="backToList">返回</button>
          <button type="submit" class="btn primary" :disabled="generating">
            <LoaderCircle v-if="generating" class="spin" :size="18" />
            <Sparkles v-else :size="18" />
            <span>{{ generating ? '生成中' : '生成题目和范文' }}</span>
          </button>
        </div>
      </form>
    </section>

    <section v-else-if="viewMode === 'list'" class="practice-list">
      <button v-for="practice in practices" :key="practice.writingId" class="practice-card" @click="openPractice(practice.writingId)">
        <div class="card-top">
          <span class="badge">{{ formatLevel(practice.difficultyLevel) }}</span>
          <span class="date">{{ formatDate(practice.createdAt) }}</span>
        </div>
        <h3>{{ practice.title }}</h3>
        <p>{{ practice.topic || 'General' }} · {{ practice.genre || 'writing' }}</p>
        <div class="card-footer">
          <span>{{ practice.wordCount }} 词</span>
          <span v-if="practice.status === 'submitted'">得分 {{ practice.score }}</span>
          <span v-else>未提交</span>
        </div>
      </button>
    </section>

    <section v-else-if="viewMode === 'empty'" class="empty-state">
      <PenLine :size="56" />
      <h2>还没有作文练习</h2>
      <p>先生成题目、范文和分析，再开始写作并提交评分。</p>
      <button class="btn primary" @click="startNew">生成作文题</button>
    </section>

    <section v-else-if="currentPractice" class="workspace">
      <div class="main-pane">
        <div class="reader-header">
          <button class="icon-btn" @click="backToList">
            <ArrowLeft :size="20" />
          </button>
          <div>
            <h2>{{ currentPractice.title }}</h2>
            <p>{{ formatLevel(currentPractice.difficultyLevel) }} · {{ currentPractice.wordCount }} 词</p>
          </div>
          <div class="inline-actions">
            <button class="btn secondary sm" :disabled="generating" @click="generatePractice">
              <Sparkles :size="16" />
              <span>重新生成</span>
            </button>
            <button class="btn danger sm" :disabled="submitting || generating" @click="deleteCurrentPractice">
              <Trash2 :size="16" />
              <span>删除</span>
            </button>
          </div>
        </div>

        <div class="prompt-box">
          <h3>作文题目</h3>
          <p>{{ currentPractice.prompt }}</p>
          <h3>写作要求</h3>
          <p>{{ currentPractice.requirements }}</p>
        </div>

        <label class="essay-editor">
          <span>我的作文</span>
          <textarea
            v-model="essay"
            :readonly="isSubmitted"
            rows="14"
            placeholder="在这里输入英文作文..."
          ></textarea>
        </label>

        <div class="editor-meta">
          <span>{{ essayWordCount }} words</span>
          <button v-if="!isSubmitted" class="btn success" :disabled="submitting || essay.trim().length === 0" @click="submitEssay">
            <LoaderCircle v-if="submitting" class="spin" :size="18" />
            <CheckCircle2 v-else :size="18" />
            <span>{{ submitting ? '评分中' : '提交评分' }}</span>
          </button>
        </div>

        <div v-if="!isSubmitted" class="reference-box">
          <label>
            <input v-model="referenceForm.viewedSampleEssay" type="checkbox">
            <span>写作过程中查看了范文</span>
          </label>
          <label>
            <input v-model="referenceForm.usedOtherReference" type="checkbox">
            <span>写作过程中使用了其他参考</span>
          </label>
          <label class="reference-note">
            <span>参考说明</span>
            <textarea v-model.trim="referenceForm.referenceNote" rows="3" placeholder="可选：填写参考的网站、书籍、AI 工具或他人帮助。"></textarea>
          </label>
        </div>

        <div v-if="isSubmitted" class="result-panel">
          <div class="score-row">
            <strong>{{ currentPractice.score }}</strong>
            <span>AI 评分</span>
          </div>
          <p class="feedback">{{ currentPractice.overallFeedback }}</p>
          <h3>修改后作文</h3>
          <pre>{{ currentPractice.correctedEssay }}</pre>
        </div>
      </div>

      <aside class="side-pane">
        <button class="btn secondary full-btn mb-md" @click="showSample = !showSample">
          <component :is="showSample ? EyeOff : Eye" :size="18" />
          <span>{{ showSample ? '隐藏范文与分析' : '查看 AI 范文' }}</span>
        </button>

        <template v-if="showSample">
          <div class="sample-card">
            <h3>AI 范文</h3>
            <pre>{{ currentPractice.sampleEssay }}</pre>
          </div>
          <div class="sample-card">
            <h3>范文翻译</h3>
            <p>{{ currentPractice.sampleTranslation }}</p>
          </div>
          <div class="sample-card">
            <h3>范文分析</h3>
            <p>{{ currentPractice.sampleAnalysis }}</p>
          </div>
        </template>

        <div v-if="isSubmitted" class="sample-card">
          <h3>参考使用声明</h3>
          <p>查看范文：{{ currentPractice.viewedSampleEssay ? '是' : '否' }}</p>
          <p>使用其他参考：{{ currentPractice.usedOtherReference ? '是' : '否' }}</p>
          <p v-if="currentPractice.referenceNote">{{ currentPractice.referenceNote }}</p>
        </div>

        <div v-if="isSubmitted" class="sample-card">
          <h3>错误标注</h3>
          <div v-if="currentPractice.errors.length === 0" class="empty-errors">没有明显错误。</div>
          <div v-for="error in currentPractice.errors" :key="error.orderIndex" class="error-item">
            <span class="error-type">{{ error.errorType }}</span>
            <p><strong>原文：</strong>{{ error.original }}</p>
            <p><strong>修改：</strong>{{ error.correction }}</p>
            <p class="explanation">{{ error.explanation }}</p>
          </div>
        </div>
      </aside>
    </section>

    <div v-if="loading" class="loading-overlay">
      <LoaderCircle class="spin" :size="42" />
    </div>
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted, reactive, ref } from 'vue';
import api from '../api/client';
import { waitForGenerationJob } from '../composables/useGenerationJob';
import type { GenerationJobAccepted, WritingPractice, WritingPracticeSummary } from '../types/api';
import { ArrowLeft, CheckCircle2, LoaderCircle, PenLine, Sparkles, Eye, EyeOff, Trash2 } from 'lucide-vue-next';

const viewMode = ref<'list' | 'empty' | 'generate' | 'workspace'>('list');
const loading = ref(false);
const generating = ref(false);
const submitting = ref(false);
const practices = ref<WritingPracticeSummary[]>([]);
const currentPractice = ref<WritingPractice | null>(null);
const essay = ref('');
const showSample = ref(false);
const referenceForm = reactive({
  viewedSampleEssay: false,
  usedOtherReference: false,
  referenceNote: '',
});

const form = reactive({
  prompt: '',
  topic: '',
  genre: 'school exam essay',
  difficultyLevel: 2,
  wordCount: 120,
});

const isSubmitted = computed(() => currentPractice.value?.status === 'submitted');
const essayWordCount = computed(() => essay.value.trim().split(/\s+/).filter(Boolean).length);

const syncReferenceForm = (practice: WritingPractice) => {
  referenceForm.viewedSampleEssay = Boolean(practice.viewedSampleEssay);
  referenceForm.usedOtherReference = Boolean(practice.usedOtherReference);
  referenceForm.referenceNote = practice.referenceNote || '';
};

const fetchPractices = async () => {
  loading.value = true;
  try {
    practices.value = await api.get<WritingPracticeSummary[]>('/api/writing-practices');
    viewMode.value = practices.value.length ? 'list' : 'empty';
  } finally {
    loading.value = false;
  }
};

const startNew = () => {
  currentPractice.value = null;
  essay.value = '';
  referenceForm.viewedSampleEssay = false;
  referenceForm.usedOtherReference = false;
  referenceForm.referenceNote = '';
  showSample.value = false;
  viewMode.value = 'generate';
};

const generatePractice = async () => {
  generating.value = true;
  try {
    const payload = {
      prompt: form.prompt || null,
      topic: form.topic || null,
      genre: form.genre,
      difficultyLevel: form.difficultyLevel,
      wordCount: form.wordCount,
    };
    const accepted = await api.post<GenerationJobAccepted>('/api/generation-jobs/writing-practice', payload);
    const data = await waitForGenerationJob<WritingPractice>(accepted);
    currentPractice.value = data;
    syncFormFromPractice(data);
    essay.value = data.userEssay || '';
    syncReferenceForm(data);
    showSample.value = false;
    practices.value = [toSummary(data), ...practices.value.filter((item) => item.writingId !== data.writingId)];
    viewMode.value = 'workspace';
  } catch (err: any) {
    alert(err.message || err);
  } finally {
    generating.value = false;
  }
};

const openPractice = async (id: number) => {
  loading.value = true;
  try {
    const data = await api.get<WritingPractice>(`/api/writing-practices/${id}`);
    currentPractice.value = data;
    syncFormFromPractice(data);
    essay.value = data.userEssay || '';
    syncReferenceForm(data);
    showSample.value = false;
    viewMode.value = 'workspace';
  } catch (err: any) {
    alert(err.message || err);
  } finally {
    loading.value = false;
  }
};

const syncFormFromPractice = (practice: WritingPractice) => {
  form.prompt = practice.prompt || '';
  form.topic = practice.topic || '';
  form.genre = practice.genre || form.genre;
  form.difficultyLevel = practice.difficultyLevel || form.difficultyLevel;
  form.wordCount = practice.wordCount || form.wordCount;
};

const deleteCurrentPractice = async () => {
  if (!currentPractice.value) return;

  const writingId = currentPractice.value.writingId;
  submitting.value = true;
  try {
    await api.delete(`/api/writing-practices/${writingId}`);
    practices.value = practices.value.filter((item) => item.writingId !== writingId);
    currentPractice.value = null;
    essay.value = '';
    referenceForm.viewedSampleEssay = false;
    referenceForm.usedOtherReference = false;
    referenceForm.referenceNote = '';
    showSample.value = false;
    viewMode.value = practices.value.length ? 'list' : 'generate';
  } catch (err: any) {
    alert(err.message || err);
  } finally {
    submitting.value = false;
  }
};

const submitEssay = async () => {
  if (!currentPractice.value) return;
  submitting.value = true;
  try {
    const data = await api.post<WritingPractice>(`/api/writing-practices/${currentPractice.value.writingId}/submit`, {
      essay: essay.value,
      sampleEssay: currentPractice.value.sampleEssay,
      sampleTranslation: currentPractice.value.sampleTranslation,
      viewedSampleEssay: referenceForm.viewedSampleEssay,
      usedOtherReference: referenceForm.usedOtherReference,
      referenceNote: referenceForm.referenceNote || null,
    });
    currentPractice.value = data;
    essay.value = data.userEssay || essay.value;
    syncReferenceForm(data);
    practices.value = practices.value.map((item) =>
      item.writingId === data.writingId
        ? { ...item, status: data.status, score: data.score, submittedAt: data.submittedAt }
        : item,
    );
  } catch (err: any) {
    alert(err.message || err);
  } finally {
    submitting.value = false;
  }
};

const backToList = () => {
  viewMode.value = practices.value.length ? 'list' : 'empty';
};

const toSummary = (practice: WritingPractice): WritingPracticeSummary => ({
  writingId: practice.writingId,
  title: practice.title,
  topic: practice.topic,
  genre: practice.genre,
  level: practice.level,
  difficultyLevel: practice.difficultyLevel,
  wordCount: practice.wordCount,
  status: practice.status,
  score: practice.score,
  createdAt: practice.createdAt,
  submittedAt: practice.submittedAt,
});

const formatLevel = (level: number) => ['未知', '基础', '初级', '中级', '高级'][level] || '初级';
const formatDate = (value: string) => new Date(value).toLocaleString();

onMounted(fetchPractices);
</script>

<style scoped>
.mb-md {
  margin-bottom: var(--spacing-md);
}

.full-btn {
  width: 100%;
}

.writing-page {
  display: flex;
  flex-direction: column;
  gap: var(--spacing-xl);
}

.page-header,
.reader-header,
.card-top,
.card-footer,
.actions,
.editor-meta,
.score-row {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: var(--spacing-md);
}

.page-header h1 {
  font-size: 1.9rem;
  margin-bottom: 4px;
}

.inline-actions {
  display: flex;
  align-items: center;
  gap: var(--spacing-sm);
  margin-left: auto;
}

.btn.sm {
  padding: 8px 12px;
  font-size: 0.85rem;
}

.btn.danger {
  background: #fee2e2;
  color: #991b1b;
}

.page-header p,
.reader-header p,
.practice-card p,
.date,
.feedback,
.explanation {
  color: var(--text-muted);
}

.panel,
.practice-card,
.empty-state,
.main-pane,
.side-pane > div {
  background: var(--bg-card);
  border: 1px solid var(--border);
  border-radius: var(--radius-lg);
  padding: var(--spacing-xl);
}

.form-grid {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: var(--spacing-lg);
}

.field {
  display: flex;
  flex-direction: column;
  gap: 8px;
  font-weight: 600;
}

.field.wide {
  grid-column: 1 / -1;
}

.field input,
.field select,
.field textarea,
.essay-editor textarea {
  padding: 12px;
  border-radius: var(--radius-md);
  border: 1px solid var(--border);
  background: var(--bg-input);
  line-height: 1.5;
}

.actions {
  margin-top: var(--spacing-lg);
}

.practice-list {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(280px, 1fr));
  gap: var(--spacing-lg);
}

.practice-card {
  text-align: left;
  cursor: pointer;
}

.practice-card h3 {
  margin: var(--spacing-md) 0 6px;
  line-height: 1.4;
}

.badge,
.error-type {
  display: inline-flex;
  padding: 4px 10px;
  border-radius: var(--radius-full);
  background: var(--primary-light);
  color: var(--primary);
  font-size: 0.78rem;
  font-weight: 700;
}

.empty-state {
  display: grid;
  place-items: center;
  text-align: center;
  gap: var(--spacing-md);
  min-height: 360px;
}

.empty-state svg {
  color: var(--primary);
  opacity: 0.35;
}

.workspace {
  display: grid;
  grid-template-columns: minmax(0, 1fr) 380px;
  gap: var(--spacing-lg);
}

.main-pane,
.side-pane {
  display: flex;
  flex-direction: column;
  gap: var(--spacing-lg);
}

.icon-btn {
  width: 40px;
  height: 40px;
  display: grid;
  place-items: center;
  border-radius: var(--radius-md);
  background: var(--bg-app);
}

.prompt-box,
.result-panel {
  background: var(--bg-app);
  border-radius: var(--radius-md);
  padding: var(--spacing-lg);
}

.reference-box {
  display: flex;
  flex-direction: column;
  gap: var(--spacing-md);
  padding: var(--spacing-lg);
  border: 1px solid var(--border);
  border-radius: var(--radius-md);
  background: var(--bg-app);
}

.reference-box label {
  display: flex;
  align-items: center;
  gap: 10px;
  color: var(--text-main);
}

.reference-box input[type='checkbox'] {
  width: 16px;
  height: 16px;
}

.reference-box .reference-note {
  align-items: stretch;
  flex-direction: column;
  gap: 8px;
}

.reference-box textarea {
  padding: 12px;
  border: 1px solid var(--border);
  border-radius: var(--radius-md);
  background: var(--bg-input);
  line-height: 1.5;
}

.prompt-box h3,
.result-panel h3,
.sample-card h3 {
  margin-bottom: 8px;
}

.essay-editor {
  display: flex;
  flex-direction: column;
  gap: 8px;
  font-weight: 700;
}

pre {
  white-space: pre-wrap;
  overflow-wrap: anywhere;
  line-height: 1.7;
}

.sample-card p {
  white-space: pre-wrap;
  line-height: 1.7;
}

.score-row {
  justify-content: flex-start;
  color: var(--primary);
}

.score-row strong {
  font-size: 2.5rem;
}

.error-item {
  display: flex;
  flex-direction: column;
  gap: 8px;
  padding: var(--spacing-md) 0;
  border-bottom: 1px solid var(--border);
}

.empty-errors {
  color: var(--text-muted);
}

.btn {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: 8px;
  min-height: 40px;
  padding: 10px 16px;
  border-radius: var(--radius-md);
  font-weight: 700;
}

.btn.primary {
  background: var(--primary);
  color: white;
}

.btn.secondary {
  background: var(--bg-input);
  color: var(--text-main);
}

.btn.success {
  background: var(--success);
  color: white;
}

.btn:disabled {
  opacity: 0.55;
  cursor: not-allowed;
}

.spin {
  animation: spin 0.8s linear infinite;
}

.loading-overlay {
  position: fixed;
  inset: 0;
  display: grid;
  place-items: center;
  background: rgba(255, 255, 255, 0.75);
  color: var(--primary);
  z-index: 100;
}

@keyframes spin {
  to {
    transform: rotate(360deg);
  }
}

@media (max-width: 980px) {
  .workspace {
    grid-template-columns: 1fr;
  }
}

@media (max-width: 640px) {
  .page-header,
  .reader-header,
  .actions,
  .editor-meta {
    align-items: stretch;
    flex-direction: column;
  }

  .form-grid {
    grid-template-columns: 1fr;
  }
}
@media (max-width: 767px) {
  .writing-page { gap: 14px; }
  .page-header { gap: 8px; flex-direction: column; align-items: stretch; }
  .page-header h1 { font-size: 1.3rem; margin-bottom: 2px; line-height: 1.25; }
  .page-header p { font-size: 0.82rem; }

  .panel,
  .practice-card,
  .empty-state,
  .main-pane,
  .side-pane > div {
    padding: 14px;
    border-radius: 14px;
  }
  .form-grid { grid-template-columns: 1fr; gap: 12px; }
  .field { font-size: 0.85rem; gap: 6px; }
  .field input, .field select, .field textarea, .essay-editor textarea {
    padding: 10px;
    font-size: 0.95rem;
  }
  .actions { margin-top: 12px; gap: 8px; flex-wrap: wrap; flex-direction: column; align-items: stretch; }
  .actions .btn { width: 100%; }

  .practice-list { grid-template-columns: 1fr; gap: 10px; }
  .practice-card h3 { font-size: 0.98rem; line-height: 1.35; margin: 8px 0 4px; }
  .badge, .error-type { font-size: 0.7rem; padding: 3px 8px; }
  .empty-state { min-height: 240px; }

  .workspace { grid-template-columns: 1fr; gap: 12px; }
  .main-pane, .side-pane { gap: 12px; }
  .icon-btn { width: 34px; height: 34px; }
  .icon-btn svg { width: 16px; height: 16px; }
  .reader-header { flex-wrap: wrap; gap: 8px; flex-direction: column; align-items: stretch; }
  .editor-meta { flex-direction: column; align-items: stretch; gap: 8px; }

  .prompt-box, .result-panel { padding: 12px; border-radius: 10px; }
  .prompt-box h3, .result-panel h3, .sample-card h3 { font-size: 0.95rem; }
  pre { font-size: 0.92rem; line-height: 1.65; }
  .sample-card p { font-size: 0.92rem; line-height: 1.65; }
  .score-row strong { font-size: 1.7rem; }
  .error-item { padding: 10px 0; gap: 6px; }
  .btn {
    min-height: 36px;
    padding: 8px 12px;
    font-size: 0.88rem;
  }
}
</style>
