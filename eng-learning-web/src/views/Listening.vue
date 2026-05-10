<template>
  <div class="listening-page">
    <header class="page-header">
      <div>
        <h1>听力训练</h1>
        <p>用大模型生成听力材料，通过 TTS 生成音频，并按难度生成听力题目。</p>
      </div>
      <button v-if="viewMode !== 'generate'" class="btn primary" @click="startNew">
        <Sparkles :size="18" />
        <span>生成听力</span>
      </button>
    </header>

    <section v-if="viewMode === 'generate'" class="generate-panel">
      <form @submit.prevent="generateListening">
        <div class="form-grid">
          <label class="field">
            <span>听力类型</span>
            <select v-model="form.contentType">
              <option value="article">文章</option>
              <option value="dialogue">对话</option>
            </select>
          </label>
          <label class="field">
            <span>材料难度</span>
            <select v-model.number="form.materialDifficultyLevel">
              <option :value="1">基础</option>
              <option :value="2">初级</option>
              <option :value="3">中级</option>
              <option :value="4">高级</option>
            </select>
          </label>
          <label class="field">
            <span>题目难度</span>
            <select v-model.number="form.questionDifficultyLevel">
              <option :value="1">基础</option>
              <option :value="2">初级</option>
              <option :value="3">中级</option>
              <option :value="4">高级</option>
            </select>
          </label>
          <label class="field">
            <span>题目数量</span>
            <input v-model.number="form.questionCount" type="number" min="3" max="10" :disabled="!form.generateQuestions">
          </label>
          <label class="field">
            <span>主题</span>
            <input v-model.trim="form.topic" type="text" placeholder="例如 campus life, technology">
          </label>
          <label class="field">
            <span>体裁</span>
            <select v-model="form.genre">
              <option value="daily conversation">日常交流</option>
              <option value="campus life">校园生活</option>
              <option value="news">新闻说明</option>
              <option value="business">商务场景</option>
              <option value="story">故事</option>
              <option value="science">科普</option>
            </select>
          </label>
        </div>

        <label class="checkbox-row">
          <input v-model="form.generateQuestions" type="checkbox">
          <span>同时生成题目</span>
        </label>

        <div class="actions">
          <button type="button" class="btn secondary" @click="viewMode = practices.length ? 'list' : 'empty'">返回</button>
          <button type="submit" class="btn primary" :disabled="generating">
            <LoaderCircle v-if="generating" class="spin" :size="18" />
            <Sparkles v-else :size="18" />
            <span>{{ generating ? '生成中' : '生成听力训练' }}</span>
          </button>
        </div>
      </form>
    </section>

    <section v-else-if="viewMode === 'list'" class="practice-list">
      <button v-for="practice in practices" :key="practice.listeningId" class="practice-card" @click="openPractice(practice.listeningId)">
        <div class="practice-top">
          <span class="badge">{{ practice.contentType === 'dialogue' ? '对话' : '文章' }}</span>
          <span class="date">{{ formatDate(practice.createdAt) }}</span>
        </div>
        <h3>{{ practice.title }}</h3>
        <p>{{ practice.topic || 'General' }} · {{ formatLevel(practice.materialDifficultyLevel) }}</p>
        <div class="practice-footer">
          <span>{{ practice.questionCount }} 题</span>
          <span v-if="practice.status === 'submitted'">得分 {{ practice.score }}</span>
          <span v-else>未提交</span>
        </div>
      </button>
    </section>

    <section v-else-if="viewMode === 'empty'" class="empty-state">
      <Headphones :size="56" />
      <h2>还没有听力训练</h2>
      <p>先生成一篇文章或一段对话，再开始听力答题。</p>
      <button class="btn primary" @click="startNew">生成听力</button>
    </section>

    <section v-else-if="currentPractice" class="player-layout">
      <div class="listening-main">
        <div class="reader-header">
          <button class="icon-btn" @click="backToList">
            <ArrowLeft :size="20" />
          </button>
          <div>
            <h2>{{ currentPractice.title }}</h2>
            <p>{{ currentPractice.contentType === 'dialogue' ? '对话' : '文章' }} · {{ formatLevel(currentPractice.materialDifficultyLevel) }}</p>
          </div>
          <div class="inline-actions">
            <button class="btn secondary sm" :disabled="generating" @click="generateListening">
              <Sparkles :size="16" />
              <span>重新生成</span>
            </button>
            <button class="btn danger sm" :disabled="submitting || generating" @click="deleteCurrentPractice">
              <Trash2 :size="16" />
              <span>删除</span>
            </button>
          </div>
        </div>

        <div class="audio-panel">
          <audio ref="audioPlayer" controls :src="audioSrc"></audio>
          <button class="btn primary" @click="playAudio">
            <Volume2 :size="18" />
            <span>播放听力</span>
          </button>
        </div>

        <div class="transcript-panel">
          <button class="toggle-btn" @click="showTranscript = !showTranscript">
            {{ showTranscript ? '隐藏原文' : '显示原文' }}
          </button>
          <pre v-if="showTranscript">{{ currentPractice.content }}</pre>
          <button class="toggle-btn" @click="showTranslation = !showTranslation">
            {{ showTranslation ? '隐藏翻译' : '显示翻译' }}
          </button>
          <p v-if="showTranslation" class="translation">{{ currentPractice.translation }}</p>
        </div>
      </div>

      <aside class="questions-panel">
        <div class="panel-title">
          <h3>听力题目</h3>
          <span>{{ answeredCount }} / {{ currentPractice.questions.length }}</span>
        </div>

        <div v-if="currentPractice.questions.length === 0" class="no-questions">
          当前训练没有生成题目。
        </div>

        <div v-for="question in currentPractice.questions" :key="question.id" class="question-block">
          <p class="question-title">{{ question.orderIndex }}. {{ question.prompt }}</p>
          <button
            v-for="option in question.options"
            :key="option.index"
            class="option-btn"
            :class="optionClass(question.id, option.index)"
            :disabled="isSubmitted"
            @click="answers[question.id] = option.index"
          >
            <span>{{ String.fromCharCode(65 + option.index) }}</span>
            <strong>{{ option.text }}</strong>
          </button>
          <div v-if="resultFor(question.id) || question.explanation" class="explanation">
            <p><strong>Correct answer:</strong> {{ resultFor(question.id)?.correctAnswer || question.correctAnswer }}</p>
            <p>{{ resultFor(question.id)?.explanation || question.explanation }}</p>
          </div>
        </div>

        <button
          v-if="currentPractice.questions.length > 0 && !isSubmitted"
          class="btn success full"
          :disabled="submitting || answeredCount !== currentPractice.questions.length"
          @click="submitAnswers"
        >
          提交答案
        </button>

        <div v-if="isSubmitted" class="score-box">
          <strong>{{ currentPractice.score }}</strong>
          <span>得分，答对 {{ currentPractice.correctCount }} / {{ currentPractice.questionCount }}</span>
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
import type { GenerationJobAccepted, ListeningPractice, ListeningPracticeSummary } from '../types/api';
import { ArrowLeft, Headphones, LoaderCircle, Sparkles, Trash2, Volume2 } from 'lucide-vue-next';

const apiBaseUrl = import.meta.env.VITE_API_BASE_URL || '';

const viewMode = ref<'list' | 'empty' | 'generate' | 'player'>('list');
const loading = ref(false);
const generating = ref(false);
const submitting = ref(false);
const showTranscript = ref(false);
const showTranslation = ref(false);
const practices = ref<ListeningPracticeSummary[]>([]);
const currentPractice = ref<ListeningPractice | null>(null);
const answers = reactive<Record<number, number>>({});
const audioPlayer = ref<HTMLAudioElement | null>(null);

const form = reactive({
  contentType: 'article',
  topic: '',
  genre: 'daily conversation',
  materialDifficultyLevel: 2,
  generateQuestions: true,
  questionDifficultyLevel: 2,
  questionCount: 5,
});

const audioSrc = computed(() => currentPractice.value ? `${apiBaseUrl}${currentPractice.value.audioUrl}` : '');
const isSubmitted = computed(() => currentPractice.value?.status === 'submitted' || Boolean(currentPractice.value?.results));
const answeredCount = computed(() => Object.keys(answers).length);

const fetchPractices = async () => {
  loading.value = true;
  try {
    practices.value = await api.get<ListeningPracticeSummary[]>('/api/listening-practices');
    viewMode.value = practices.value.length ? 'list' : 'empty';
  } finally {
    loading.value = false;
  }
};

const startNew = () => {
  currentPractice.value = null;
  viewMode.value = 'generate';
};

const generateListening = async () => {
  generating.value = true;
  try {
    const accepted = await api.post<GenerationJobAccepted>('/api/generation-jobs/listening-practice', form);
    const data = await waitForGenerationJob<ListeningPractice>(accepted);
    currentPractice.value = data;
    syncFormFromPractice(data);
    resetAnswerState(data);
    practices.value = [toSummary(data), ...practices.value.filter((item) => item.listeningId !== data.listeningId)];
    showTranscript.value = false;
    showTranslation.value = false;
    viewMode.value = 'player';
  } catch (err: any) {
    alert(err.message || err);
  } finally {
    generating.value = false;
  }
};

const openPractice = async (id: number) => {
  loading.value = true;
  try {
    const data = await api.get<ListeningPractice>(`/api/listening-practices/${id}`);
    currentPractice.value = data;
    syncFormFromPractice(data);
    resetAnswerState(data);
    showTranscript.value = false;
    showTranslation.value = false;
    viewMode.value = 'player';
  } catch (err: any) {
    alert(err.message || err);
  } finally {
    loading.value = false;
  }
};

const syncFormFromPractice = (practice: ListeningPractice) => {
  form.contentType = practice.contentType;
  form.topic = practice.topic || '';
  form.genre = practice.genre || form.genre;
  form.materialDifficultyLevel = practice.materialDifficultyLevel || form.materialDifficultyLevel;
  form.questionDifficultyLevel = practice.questionDifficultyLevel || form.questionDifficultyLevel;
  form.questionCount = practice.questionCount || form.questionCount;
  form.generateQuestions = practice.questionCount > 0;
};

const deleteCurrentPractice = async () => {
  if (!currentPractice.value) return;

  const listeningId = currentPractice.value.listeningId;
  submitting.value = true;
  try {
    await api.delete(`/api/listening-practices/${listeningId}`);
    practices.value = practices.value.filter((item) => item.listeningId !== listeningId);
    currentPractice.value = null;
    Object.keys(answers).forEach((key) => delete answers[Number(key)]);
    viewMode.value = practices.value.length ? 'list' : 'generate';
  } catch (err: any) {
    alert(err.message || err);
  } finally {
    submitting.value = false;
  }
};

const submitAnswers = async () => {
  if (!currentPractice.value) return;
  submitting.value = true;
  try {
    const payload = {
      answers: Object.entries(answers).map(([questionId, selectedIndex]) => ({
        questionId: Number(questionId),
        selectedIndex,
      })),
    };
    const result = await api.post<any>(`/api/listening-practices/${currentPractice.value.listeningId}/submit`, payload);
    currentPractice.value = {
      ...currentPractice.value,
      status: result.status,
      score: result.score,
      correctCount: result.correctCount,
      submittedAt: result.submittedAt,
      results: result.results,
    };
    practices.value = practices.value.map((item) =>
      item.listeningId === result.listeningId
        ? { ...item, status: result.status, score: result.score, correctCount: result.correctCount, submittedAt: result.submittedAt }
        : item,
    );
  } catch (err: any) {
    alert(err.message || err);
  } finally {
    submitting.value = false;
  }
};

const resetAnswerState = (practice: ListeningPractice) => {
  Object.keys(answers).forEach((key) => delete answers[Number(key)]);
  practice.results?.forEach((item) => {
    if (item.selectedIndex != null) {
      answers[item.questionId] = item.selectedIndex;
    }
  });
};

const playAudio = async () => {
  await audioPlayer.value?.play();
};

const backToList = () => {
  viewMode.value = practices.value.length ? 'list' : 'empty';
};

const optionClass = (questionId: number, optionIndex: number) => {
  const result = resultFor(questionId);
  if (!result) {
    return { selected: answers[questionId] === optionIndex };
  }

  return {
    selected: answers[questionId] === optionIndex,
    correct: result.correctIndex === optionIndex,
    wrong: result.selectedIndex === optionIndex && !result.isCorrect,
  };
};

const resultFor = (questionId: number) => {
  return currentPractice.value?.results?.find((item) => item.questionId === questionId);
};

const toSummary = (practice: ListeningPractice): ListeningPracticeSummary => ({
  listeningId: practice.listeningId,
  title: practice.title,
  contentType: practice.contentType,
  topic: practice.topic,
  genre: practice.genre,
  materialLevel: practice.materialLevel,
  materialDifficultyLevel: practice.materialDifficultyLevel,
  questionLevel: practice.questionLevel,
  questionDifficultyLevel: practice.questionDifficultyLevel,
  status: practice.status,
  questionCount: practice.questionCount,
  score: practice.score,
  correctCount: practice.correctCount,
  audioUrl: practice.audioUrl,
  createdAt: practice.createdAt,
  submittedAt: practice.submittedAt,
});

const formatLevel = (level: number) => ['未知', '基础', '初级', '中级', '高级'][level] || '初级';
const formatDate = (value: string) => new Date(value).toLocaleString();

onMounted(fetchPractices);
</script>

<style scoped>
.listening-page {
  display: flex;
  flex-direction: column;
  gap: var(--spacing-xl);
}

.page-header,
.reader-header,
.practice-top,
.practice-footer,
.panel-title,
.actions {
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
.date {
  color: var(--text-muted);
}

.generate-panel,
.listening-main,
.questions-panel,
.practice-card,
.empty-state {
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

.field input,
.field select {
  min-height: 42px;
  padding: 10px 12px;
  border-radius: var(--radius-md);
  border: 1px solid var(--border);
  background: var(--bg-input);
}

.checkbox-row {
  display: flex;
  align-items: center;
  gap: 10px;
  margin: var(--spacing-lg) 0;
  font-weight: 600;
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

.badge {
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

.player-layout {
  display: grid;
  grid-template-columns: minmax(0, 1fr) 380px;
  gap: var(--spacing-lg);
}

.listening-main,
.questions-panel {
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

.audio-panel {
  display: grid;
  grid-template-columns: minmax(0, 1fr) auto;
  gap: var(--spacing-md);
  align-items: center;
  padding: var(--spacing-lg);
  background: var(--bg-app);
  border-radius: var(--radius-md);
}

.audio-panel audio {
  width: 100%;
}

.transcript-panel {
  display: flex;
  flex-direction: column;
  gap: var(--spacing-md);
}

.toggle-btn {
  align-self: flex-start;
  background: transparent;
  color: var(--primary);
  font-weight: 700;
}

pre,
.translation {
  white-space: pre-wrap;
  line-height: 1.7;
  background: var(--bg-app);
  border-radius: var(--radius-md);
  padding: var(--spacing-lg);
  overflow-wrap: anywhere;
}

.question-block {
  display: flex;
  flex-direction: column;
  gap: 10px;
  padding-bottom: var(--spacing-lg);
  border-bottom: 1px solid var(--border);
}

.question-title {
  font-weight: 700;
  line-height: 1.5;
}

.option-btn {
  display: grid;
  grid-template-columns: 30px minmax(0, 1fr);
  gap: 10px;
  align-items: center;
  padding: 12px;
  border-radius: var(--radius-md);
  background: var(--bg-input);
  border: 1px solid transparent;
  text-align: left;
}

.option-btn span {
  width: 26px;
  height: 26px;
  display: grid;
  place-items: center;
  border-radius: 50%;
  background: white;
  font-weight: 800;
}

.option-btn strong {
  overflow-wrap: anywhere;
}

.option-btn.selected {
  border-color: var(--primary);
  background: var(--primary-light);
}

.option-btn.correct {
  border-color: var(--success);
  background: #f0fdf4;
}

.option-btn.wrong {
  border-color: var(--danger);
  background: #fef2f2;
}

.explanation {
  font-size: 0.9rem;
  color: var(--text-muted);
  line-height: 1.5;
}

.score-box {
  display: flex;
  align-items: center;
  gap: var(--spacing-md);
  padding: var(--spacing-lg);
  border-radius: var(--radius-md);
  background: var(--primary-light);
  color: var(--primary);
}

.score-box strong {
  font-size: 2rem;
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

.btn.full {
  width: 100%;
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
  .player-layout {
    grid-template-columns: 1fr;
  }
}

@media (max-width: 640px) {
  .page-header,
  .reader-header,
  .audio-panel,
  .actions {
    align-items: stretch;
    flex-direction: column;
  }

  .form-grid {
    grid-template-columns: 1fr;
  }
}
@media (max-width: 767px) {
  .listening-page { gap: 14px; }
  .page-header { gap: 8px; flex-wrap: wrap; align-items: flex-start; flex-direction: column; align-items: stretch; }
  .page-header h1 { font-size: 1.3rem; margin-bottom: 2px; line-height: 1.25; }
  .page-header p { font-size: 0.82rem; }

  .generate-panel,
  .listening-main,
  .questions-panel,
  .practice-card,
  .empty-state {
    padding: 14px;
    border-radius: 14px;
  }
  .form-grid { grid-template-columns: 1fr; gap: 12px; }
  .field { font-size: 0.85rem; gap: 6px; }
  .field input, .field select {
    min-height: 38px;
    padding: 8px 10px;
  }
  .checkbox-row { margin: 10px 0; font-size: 0.85rem; }
  .practice-list { grid-template-columns: 1fr; gap: 10px; }
  .practice-card h3 { font-size: 0.98rem; line-height: 1.35; }
  .badge { font-size: 0.7rem; padding: 3px 8px; }
  .empty-state { min-height: 240px; }

  .player-layout { grid-template-columns: 1fr; gap: 12px; }
  .listening-main, .questions-panel { gap: 12px; }
  .icon-btn { width: 34px; height: 34px; }
  .icon-btn svg { width: 16px; height: 16px; }

  .audio-panel {
    grid-template-columns: 1fr;
    gap: 8px;
    padding: 12px;
  }
  pre, .translation {
    padding: 12px;
    font-size: 0.92rem;
    line-height: 1.65;
  }
  .question-block { gap: 8px; padding-bottom: 12px; }
  .question-title { font-size: 0.92rem; }
  .option-btn { padding: 9px 10px; gap: 8px; }
  .option-btn span { width: 22px; height: 22px; font-size: 0.78rem; }
  .option-btn strong { font-size: 0.88rem; }
  .explanation { font-size: 0.82rem; }

  .score-box {
    padding: 12px;
    gap: 10px;
    border-radius: 12px;
  }
  .score-box strong { font-size: 1.5rem; }
  .btn {
    min-height: 36px;
    padding: 8px 12px;
    font-size: 0.88rem;
  }
  .actions { gap: 8px; flex-wrap: wrap; }
}
</style>
