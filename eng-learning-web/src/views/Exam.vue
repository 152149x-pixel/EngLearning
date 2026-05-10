<template>
  <div class="practice-center">
    <!-- Main Dashboard -->
    <div v-if="viewMode === 'dashboard'" class="dashboard fade-in">
      <header class="page-header">
        <h1>{{ $t('exam.title') || '练习中心' }}</h1>
        <p>{{ $t('exam.subtitle') || '选择一个练习项目开始学习，或查看您的历史学习记录。' }}</p>
      </header>

      <div class="modules-grid">
        <router-link to="/listening" class="module-card listening">
          <div class="module-icon"><Headphones :size="48" /></div>
          <div class="module-info">
            <h3>{{ $t('exam.listening') || '听力' }}</h3>
            <p>提升您的英语听力水平</p>
          </div>
          <ChevronRight class="arrow" :size="20" />
        </router-link>
        
        <div class="module-card reading" @click="enterPracticeType('reading')">
          <div class="module-icon"><BookOpen :size="48" /></div>
          <div class="module-info">
            <h3>{{ $t('exam.reading') || '阅读理解' }}</h3>
            <p>通过短文阅读提高理解能力</p>
          </div>
          <ChevronRight class="arrow" :size="20" />
        </div>

        <div class="module-card cloze" @click="enterPracticeType('cloze')">
          <div class="module-icon"><PenLine :size="48" /></div>
          <div class="module-info">
            <h3>{{ $t('exam.cloze') || '完形填空' }}</h3>
            <p>考察词汇与语法的综合运用</p>
          </div>
          <ChevronRight class="arrow" :size="20" />
        </div>

        <div class="module-card current-affairs" @click="enterCurrentAffairs">
          <div class="module-icon"><Newspaper :size="48" /></div>
          <div class="module-info">
            <h3>时事阅读</h3>
            <p>阅读今日新闻材料并完成理解题</p>
          </div>
          <ChevronRight class="arrow" :size="20" />
        </div>

        <router-link to="/writing" class="module-card writing">
          <div class="module-icon"><Pencil :size="48" /></div>
          <div class="module-info">
            <h3>{{ $t('exam.writing') || '作文' }}</h3>
            <p>锻炼书面表达能力</p>
          </div>
          <ChevronRight class="arrow" :size="20" />
        </router-link>
      </div>

      <div class="recent-section">
        <div class="section-header">
          <h3>最近练习</h3>
        </div>
        <div v-if="loadingRecent" class="loading-state">
          <LoaderCircle class="spin" :size="24" />
        </div>
        <div v-else-if="recentPractices.length === 0" class="empty-mini">
          <p>暂无练习记录</p>
        </div>
        <div v-else class="recent-list">
          <div v-for="item in recentPractices" :key="item.practiceId" class="recent-item" @click="openPractice(item.practiceId)">
            <span class="type-badge" :class="item.practiceType">{{ item.practiceType === 'reading' ? '阅读' : '完形' }}</span>
            <span class="title">{{ item.title }}</span>
            <span class="score" v-if="item.status === 'submitted'">{{ item.score }}分</span>
            <span class="status-pending" v-else>未提交</span>
            <span class="date">{{ formatDate(item.createdAt) }}</span>
          </div>
        </div>
      </div>
    </div>

    <div v-else-if="viewMode === 'currentAffairsList'" class="list-view fade-in">
      <header class="page-header">
        <div class="header-left">
          <button @click="viewMode = 'dashboard'" class="icon-btn">
            <ArrowLeft :size="20" />
          </button>
          <div>
            <h1>时事阅读</h1>
            <p>今日自动生成的英文新闻阅读练习。</p>
          </div>
        </div>
        <button class="btn primary" :disabled="loading" @click="fetchCurrentAffairs">
          <Newspaper :size="18" />
          <span>刷新今日材料</span>
        </button>
      </header>

      <div v-if="loading" class="loading-state">
        <LoaderCircle class="spin" :size="40" />
        <p>正在加载...</p>
      </div>

      <div v-else-if="currentAffairsList.length === 0" class="empty-state">
        <Newspaper :size="64" />
        <h2>今日暂无时事阅读</h2>
        <p>后端定时任务生成后会显示在这里。</p>
      </div>

      <div v-else class="practice-grid">
        <div v-for="reading in currentAffairsList" :key="reading.id" class="practice-card" @click="openCurrentAffairs(reading)">
          <div class="card-meta">
            <span class="badge">{{ formatLevel(reading.difficultyLevel) }}</span>
            <span class="date">{{ formatDate(reading.generatedAt) }}</span>
          </div>
          <h3>{{ reading.title }}</h3>
          <p class="topic">{{ reading.topic }} · {{ reading.genre }}</p>
          <div class="card-footer">
            <span>{{ reading.questions.length }} 题</span>
            <span class="pending">{{ reading.day }}</span>
          </div>
        </div>
      </div>
    </div>

    <!-- Practice Type List View -->
    <div v-else-if="viewMode === 'list'" class="list-view fade-in">
      <header class="page-header">
        <div class="header-left">
          <button @click="viewMode = 'dashboard'" class="icon-btn">
            <ArrowLeft :size="20" />
          </button>
          <div>
            <h1>{{ activeType === 'reading' ? '阅读理解' : '完形填空' }}</h1>
            <p>{{ activeType === 'reading' ? '通过 AI 生成的短文进行阅读理解练习。' : '根据上下文在空格处填入最合适的单词。' }}</p>
          </div>
        </div>
        <button class="btn primary" @click="viewMode = 'generate'">
          <Sparkles :size="18" />
          <span>开始新练习</span>
        </button>
      </header>

      <div v-if="loading" class="loading-state">
        <LoaderCircle class="spin" :size="40" />
        <p>加载中...</p>
      </div>

      <div v-else-if="practices.length === 0" class="empty-state">
        <BookOpen :size="64" />
        <h2>还没有练习记录</h2>
        <p>点击上方按钮，让 AI 为您生成一份专属练习。</p>
        <button class="btn primary mt-lg" @click="viewMode = 'generate'">生成练习</button>
      </div>

      <div v-else class="practice-grid">
        <div v-for="practice in practices" :key="practice.practiceId" class="practice-card" @click="openPractice(practice.practiceId)">
          <div class="card-meta">
            <span class="badge">{{ formatLevel(practice.difficultyLevel) }}</span>
            <span class="date">{{ formatDate(practice.createdAt) }}</span>
          </div>
          <h3>{{ practice.title }}</h3>
          <p class="topic">{{ practice.topic || 'General' }} · {{ practice.genre || 'Practice' }}</p>
          <div class="card-footer">
            <span>{{ practice.questionCount }} 题</span>
            <div class="status-box">
              <span v-if="practice.status === 'submitted'" class="score">{{ practice.score }} 分</span>
              <span v-else class="pending">未完成</span>
            </div>
          </div>
        </div>
      </div>
    </div>

    <!-- Generate View -->
    <div v-else-if="viewMode === 'generate'" class="generate-view fade-in">
      <header class="page-header">
        <button @click="viewMode = 'list'" class="icon-btn">
          <ArrowLeft :size="20" />
        </button>
        <h1>生成{{ activeType === 'reading' ? '阅读' : '完形' }}练习</h1>
      </header>

      <div class="generate-card">
        <form @submit.prevent="handleGenerate">
          <div class="form-grid">
            <div class="form-group">
              <label>主题 (Topic)</label>
              <input v-model="genForm.topic" type="text" placeholder="例如：Technology, Travel, Music...">
            </div>
            <div class="form-group">
              <label>体裁 (Genre)</label>
              <select v-model="genForm.genre">
                <option value="story">故事 (Story)</option>
                <option value="news">新闻 (News)</option>
                <option value="essay">议论文 (Essay)</option>
                <option value="science">科普 (Science)</option>
                <option value="biography">传记 (Biography)</option>
              </select>
            </div>
            <div class="form-group">
              <label>难度 (Difficulty)</label>
              <select v-model.number="genForm.difficultyLevel">
                <option :value="1">基础 (Basic)</option>
                <option :value="2">初级 (Elementary)</option>
                <option :value="3">中级 (Intermediate)</option>
                <option :value="4">高级 (Advanced)</option>
              </select>
            </div>
            <div class="form-group">
              <label>题目数量 (Questions)</label>
              <input v-model.number="genForm.questionCount" type="number" min="3" max="30">
            </div>
          </div>

          <div class="generate-actions">
            <button type="button" class="btn secondary" @click="viewMode = 'list'">取消</button>
            <button type="submit" class="btn primary" :disabled="submitting">
              <LoaderCircle v-if="submitting" class="spin" :size="18" />
              <Sparkles v-else :size="18" />
              <span>{{ submitting ? '生成中...' : '立即生成' }}</span>
            </button>
          </div>
        </form>
      </div>
    </div>

    <!-- Player View -->
    <div v-else-if="viewMode === 'player' && currentPractice" class="player-view fade-in">
      <div class="player-layout">
        <!-- Left: Passage -->
        <div class="passage-pane">
          <header class="pane-header">
            <button @click="viewMode = 'list'" class="icon-btn">
              <ArrowLeft :size="20" />
            </button>
            <div class="title-area">
              <h2>{{ currentPractice.title }}</h2>
              <span class="badge">{{ activeType === 'reading' ? '阅读' : '完形' }} · {{ formatLevel(currentPractice.difficultyLevel) }}</span>
            </div>
            <div class="inline-actions">
              <button class="btn secondary sm" :disabled="submitting" @click="handleGenerate">
                <Sparkles :size="16" />
                <span>重新生成</span>
              </button>
              <button class="btn danger sm" :disabled="submitting" @click="deleteCurrentPractice">
                <Trash2 :size="16" />
                <span>删除</span>
              </button>
            </div>
          </header>
          
          <div class="passage-content">
            <div class="text-body" :class="{ 'cloze-mode': activeType === 'cloze' }">
              <p v-for="(p, i) in passageParagraphs" :key="i">{{ p }}</p>
            </div>
            
            <div class="translation-area">
              <button class="text-btn" @click="showTranslation = !showTranslation">
                {{ showTranslation ? '隐藏翻译' : '查看中文对照' }}
              </button>
              <div v-if="showTranslation" class="translation-content fade-in">
                <p v-for="(p, i) in translationParagraphs" :key="i">{{ p }}</p>
              </div>
            </div>
          </div>
        </div>

        <!-- Right: Questions -->
        <aside class="questions-pane">
          <div class="pane-header">
            <h3>练习题目</h3>
            <span class="progress">{{ answeredCount }} / {{ currentPractice.questions.length }}</span>
          </div>

          <div class="questions-scroll">
            <div v-for="q in currentPractice.questions" :key="q.id" class="question-item">
              <p class="question-prompt">
                <span class="q-num">{{ q.orderIndex }}.</span>
                {{ q.prompt }}
              </p>
              <div class="options-grid">
                <button 
                  v-for="opt in q.options" 
                  :key="opt.index"
                  class="option-btn"
                  :class="getOptionClass(q.id, opt.index)"
                  :disabled="isSubmitted"
                  @click="selectAnswer(q.id, opt.index)"
                >
                  <span class="opt-idx">{{ String.fromCharCode(65 + opt.index) }}</span>
                  <span class="opt-text">{{ opt.text }}</span>
                </button>
              </div>
              
              <div v-if="getResult(q.id) || q.explanation" class="explanation-box fade-in">
                <div class="correct-answer">Correct answer: <strong>{{ getResult(q.id)?.correctAnswer || q.correctAnswer }}</strong></div>
                <p class="explanation">{{ getResult(q.id)?.explanation || q.explanation }}</p>
              </div>
            </div>
          </div>

          <div class="pane-footer">
            <div v-if="isSubmitted" class="score-summary">
              <div class="score-circle">
                <span class="num">{{ currentPractice.score }}</span>
                <span class="label">得分</span>
              </div>
              <div class="details">
                <p>答对 <strong>{{ currentPractice.correctCount }}</strong> / {{ currentPractice.questionCount }} 题</p>
                <p class="date">{{ formatDate(currentPractice.submittedAt!) }}</p>
              </div>
            </div>
            <button 
              v-else 
              class="btn primary full-btn" 
              :disabled="submitting || answeredCount < currentPractice.questions.length"
              @click="handleSubmit"
            >
              <LoaderCircle v-if="submitting" class="spin" :size="18" />
              <CheckCircle2 v-else :size="18" />
              <span>提交答案</span>
            </button>
          </div>
        </aside>
      </div>
    </div>

    <div v-else-if="viewMode === 'currentAffairs' && currentAffairs" class="player-view fade-in">
      <div class="player-layout">
        <div class="passage-pane">
          <header class="pane-header">
            <button @click="viewMode = 'currentAffairsList'" class="icon-btn">
              <ArrowLeft :size="20" />
            </button>
            <div class="title-area">
              <h2>{{ currentAffairs.title }}</h2>
              <span class="badge">时事阅读 · {{ formatLevel(currentAffairs.difficultyLevel) }}</span>
            </div>
          </header>

          <div class="passage-content">
            <div class="headlines-box">
              <strong>参考新闻</strong>
              <ul>
                <li v-for="headline in currentAffairs.headlines" :key="headline">{{ headline }}</li>
              </ul>
            </div>
            <div class="text-body">
              <p v-for="(p, i) in currentAffairsParagraphs" :key="i">{{ p }}</p>
            </div>
            <div class="translation-area">
              <button class="text-btn" @click="showTranslation = !showTranslation">
                {{ showTranslation ? '隐藏翻译' : '显示翻译' }}
              </button>
              <div v-if="showTranslation" class="translation-content fade-in">
                <p v-for="(p, i) in currentAffairsTranslationParagraphs" :key="i">{{ p }}</p>
              </div>
            </div>
          </div>
        </div>

        <aside class="questions-pane">
          <div class="pane-header">
            <h3>时事题目</h3>
            <span class="progress">{{ answeredCount }} / {{ currentAffairs.questions.length }}</span>
          </div>

          <div class="questions-scroll">
            <div v-for="q in currentAffairs.questions" :key="q.id" class="question-item">
              <p class="question-prompt">
                <span class="q-num">{{ q.orderIndex }}.</span>
                {{ q.prompt }}
              </p>
              <div class="options-grid">
                <button
                  v-for="opt in q.options"
                  :key="opt.index"
                  class="option-btn"
                  :class="getCurrentAffairsOptionClass(q.id, opt.index)"
                  :disabled="Boolean(currentAffairsResult)"
                  @click="selectAnswer(q.id, opt.index)"
                >
                  <span class="opt-idx">{{ String.fromCharCode(65 + opt.index) }}</span>
                  <span class="opt-text">{{ opt.text }}</span>
                </button>
              </div>
              <div v-if="getCurrentAffairsResult(q.id) || q.explanation" class="explanation-box fade-in">
                <div class="correct-answer">Correct answer: <strong>{{ getCurrentAffairsResult(q.id)?.correctAnswer || q.correctAnswer }}</strong></div>
                <p class="explanation">{{ getCurrentAffairsResult(q.id)?.explanation || q.explanation }}</p>
              </div>
            </div>
          </div>

          <div class="pane-footer">
            <div v-if="currentAffairsResult" class="score-summary">
              <div class="score-circle">
                <span class="num">{{ currentAffairsResult.score }}</span>
                <span class="label">分</span>
              </div>
              <div class="details">
                <p>答对 <strong>{{ currentAffairsResult.correctCount }}</strong> / {{ currentAffairsResult.questionCount }} 题</p>
              </div>
            </div>
            <button
              v-else
              class="btn primary full-btn"
              :disabled="submitting || answeredCount < currentAffairs.questions.length"
              @click="submitCurrentAffairs"
            >
              <LoaderCircle v-if="submitting" class="spin" :size="18" />
              <CheckCircle2 v-else :size="18" />
              <span>提交答案</span>
            </button>
          </div>
        </aside>
      </div>
    </div>
  </div>
</template>

<script setup lang="ts">
import { ref, reactive, onMounted, computed } from 'vue';
import api from '../api/client';
import { waitForGenerationJob } from '../composables/useGenerationJob';
import type { 
  AiPractice, 
  AiPracticeSummary, 
  AiPracticeQuestionResult,
  CurrentAffairsQuestionResult,
  CurrentAffairsReading,
  CurrentAffairsSubmitResult,
  GenerationJobAccepted,
} from '../types/api';
import { 
  Headphones, 
  BookOpen, 
  PenLine, 
  Pencil, 
  Newspaper,
  ChevronRight, 
  ArrowLeft, 
  Sparkles,
  LoaderCircle,
  CheckCircle2,
  Trash2
} from 'lucide-vue-next';

// View States
const viewMode = ref<'dashboard' | 'list' | 'generate' | 'player' | 'currentAffairsList' | 'currentAffairs'>('dashboard');
const activeType = ref<'reading' | 'cloze' | null>(null);

// Data States
const practices = ref<AiPracticeSummary[]>([]);
const recentPractices = ref<AiPracticeSummary[]>([]);
const currentPractice = ref<AiPractice | null>(null);
const currentAffairsList = ref<CurrentAffairsReading[]>([]);
const currentAffairs = ref<CurrentAffairsReading | null>(null);
const currentAffairsResult = ref<CurrentAffairsSubmitResult | null>(null);
const answers = reactive<Record<number, number>>({});

// UI States
const loading = ref(false);
const loadingRecent = ref(false);
const submitting = ref(false);
const showTranslation = ref(false);

const genForm = reactive({
  topic: '',
  genre: 'essay',
  difficultyLevel: 2,
  questionCount: 5
});

// Computed
const passageParagraphs = computed(() => currentPractice.value?.passage.split('\n').filter(p => p.trim()) || []);
const translationParagraphs = computed(() => currentPractice.value?.translation.split('\n').filter(p => p.trim()) || []);
const currentAffairsParagraphs = computed(() => currentAffairs.value?.passage.split('\n').filter(p => p.trim()) || []);
const currentAffairsTranslationParagraphs = computed(() => currentAffairs.value?.translation.split('\n').filter(p => p.trim()) || []);
const answeredCount = computed(() => Object.keys(answers).length);
const isSubmitted = computed(() => currentPractice.value?.status === 'submitted');

// Methods
const fetchRecent = async () => {
  loadingRecent.value = true;
  try {
    const data = await api.get<AiPracticeSummary[]>('/api/practices?limit=5');
    recentPractices.value = data;
  } catch (err) {
    console.error(err);
  } finally {
    loadingRecent.value = false;
  }
};

const enterPracticeType = async (type: 'reading' | 'cloze') => {
  activeType.value = type;
  viewMode.value = 'list';
  loading.value = true;
  try {
    const data = await api.get<AiPracticeSummary[]>(`/api/practices?practiceType=${type}`);
    practices.value = data;
  } catch (err) {
    console.error(err);
  } finally {
    loading.value = false;
  }
};

const handleGenerate = async () => {
  if (!activeType.value) return;
  submitting.value = true;
  try {
    const payload = {
      ...genForm,
      practiceType: activeType.value
    };
    const accepted = await api.post<GenerationJobAccepted>('/api/generation-jobs/ai-practice', payload);
    const data = await waitForGenerationJob<AiPractice>(accepted);
    currentPractice.value = data;
    syncFormFromPractice(data);
    resetAnswers(data);
    practices.value = [toSummary(data), ...practices.value.filter((item) => item.practiceId !== data.practiceId)];
    recentPractices.value = [toSummary(data), ...recentPractices.value.filter((item) => item.practiceId !== data.practiceId)].slice(0, 5);
    viewMode.value = 'player';
    showTranslation.value = false;
  } catch (err: any) {
    alert(err.message || '生成练习失败');
  } finally {
    submitting.value = false;
  }
};

const enterCurrentAffairs = async () => {
  viewMode.value = 'currentAffairsList';
  await fetchCurrentAffairs();
};

const fetchCurrentAffairs = async () => {
  loading.value = true;
  try {
    currentAffairsList.value = await api.get<CurrentAffairsReading[]>('/api/practices/current-affairs/today/list');
  } catch (err: any) {
    alert(err.message || err);
  } finally {
    loading.value = false;
  }
};

const openCurrentAffairs = (reading: CurrentAffairsReading) => {
  currentAffairs.value = reading;
  currentAffairsResult.value = null;
  resetCurrentAffairsAnswers();
  showTranslation.value = false;
  viewMode.value = 'currentAffairs';
};

const openPractice = async (id: number) => {
  loading.value = true;
  try {
    const data = await api.get<AiPractice>(`/api/practices/${id}`);
    currentPractice.value = data;
    activeType.value = data.practiceType;
    syncFormFromPractice(data);
    resetAnswers(data);
    viewMode.value = 'player';
    showTranslation.value = false;
  } catch (err: any) {
    alert(err.message || '获取练习详情失败');
  } finally {
    loading.value = false;
  }
};

const resetAnswers = (practice: AiPractice) => {
  // Clear old answers
  Object.keys(answers).forEach(k => delete answers[Number(k)]);
  
  // If already submitted, load saved answers from results
  if (practice.results) {
    practice.results.forEach(r => {
      if (r.selectedIndex !== null && r.selectedIndex !== undefined) {
        answers[r.questionId] = r.selectedIndex;
      }
    });
  }
};

const selectAnswer = (questionId: number, index: number) => {
  if (isSubmitted.value) return;
  answers[questionId] = index;
};

const resetCurrentAffairsAnswers = () => {
  Object.keys(answers).forEach(k => delete answers[Number(k)]);
};

const syncFormFromPractice = (practice: AiPractice) => {
  genForm.topic = practice.topic || '';
  genForm.genre = practice.genre || genForm.genre;
  genForm.difficultyLevel = practice.difficultyLevel || genForm.difficultyLevel;
  genForm.questionCount = practice.questionCount || genForm.questionCount;
};

const deleteCurrentPractice = async () => {
  if (!currentPractice.value) return;

  const practiceId = currentPractice.value.practiceId;
  submitting.value = true;
  try {
    await api.delete(`/api/practices/${practiceId}`);
    practices.value = practices.value.filter((item) => item.practiceId !== practiceId);
    recentPractices.value = recentPractices.value.filter((item) => item.practiceId !== practiceId);
    currentPractice.value = null;
    resetCurrentAffairsAnswers();
    viewMode.value = practices.value.length ? 'list' : 'generate';
  } catch (err: any) {
    alert(err.message || err);
  } finally {
    submitting.value = false;
  }
};

const submitCurrentAffairs = async () => {
  if (!currentAffairs.value) return;
  submitting.value = true;
  try {
    currentAffairsResult.value = await api.post<CurrentAffairsSubmitResult>(
      `/api/practices/current-affairs/${currentAffairs.value.id}/submit`,
      {
        answers: Object.entries(answers).map(([questionId, selectedIndex]) => ({
          questionId: Number(questionId),
          selectedIndex,
        })),
      },
    );
  } catch (err: any) {
    alert(err.message || err);
  } finally {
    submitting.value = false;
  }
};

const handleSubmit = async () => {
  if (!currentPractice.value || isSubmitted.value) return;
  submitting.value = true;
  try {
    const payload = {
      answers: Object.entries(answers).map(([id, idx]) => ({
        questionId: Number(id),
        selectedIndex: idx
      }))
    };
    const result = await api.post<any>(`/api/practices/${currentPractice.value.practiceId}/submit`, payload);
    
    // Update current practice with results
    currentPractice.value = {
      ...currentPractice.value,
      ...result
    };
    
    // Update lists
    fetchRecent();
    if (activeType.value) {
      enterPracticeType(activeType.value);
    }
  } catch (err: any) {
    alert(err.message || '提交失败');
  } finally {
    submitting.value = false;
  }
};

const getResult = (questionId: number): AiPracticeQuestionResult | undefined => {
  return currentPractice.value?.results?.find(r => r.questionId === questionId);
};

const getOptionClass = (questionId: number, index: number) => {
  const result = getResult(questionId);
  if (!result) {
    return { active: answers[questionId] === index };
  }
  
  return {
    active: answers[questionId] === index,
    correct: result.correctIndex === index,
    wrong: answers[questionId] === index && !result.isCorrect
  };
};

const getCurrentAffairsResult = (questionId: number): CurrentAffairsQuestionResult | undefined => {
  return currentAffairsResult.value?.results.find(r => r.questionId === questionId);
};

const getCurrentAffairsOptionClass = (questionId: number, index: number) => {
  const result = getCurrentAffairsResult(questionId);
  if (!result) {
    return { active: answers[questionId] === index };
  }

  return {
    active: answers[questionId] === index,
    correct: result.correctIndex === index,
    wrong: answers[questionId] === index && !result.isCorrect,
  };
};

const formatLevel = (level: number) => ['未知', '基础', '初级', '中级', '高级'][level] || '中级';

const toSummary = (practice: AiPractice): AiPracticeSummary => ({
  practiceId: practice.practiceId,
  practiceType: practice.practiceType,
  title: practice.title,
  topic: practice.topic,
  genre: practice.genre,
  level: practice.level,
  difficultyLevel: practice.difficultyLevel,
  status: practice.status,
  questionCount: practice.questionCount,
  score: practice.score,
  correctCount: practice.correctCount,
  createdAt: practice.createdAt,
  submittedAt: practice.submittedAt,
});

const formatDate = (dateStr: string) => {
  const date = new Date(dateStr);
  return date.toLocaleDateString() + ' ' + date.toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' });
};

onMounted(() => {
  fetchRecent();
});
</script>

<style scoped>
.practice-center {
  max-width: 1200px;
  margin: 0 auto;
}

.page-header {
  margin-bottom: var(--spacing-xl);
  display: flex;
  justify-content: space-between;
  align-items: center;
}

.page-header h1 {
  font-size: 2rem;
  color: var(--text-main);
  margin-bottom: 4px;
}

.page-header p {
  color: var(--text-muted);
}

.header-left {
  display: flex;
  align-items: center;
  gap: var(--spacing-md);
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

/* Dashboard Grid */
.modules-grid {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(260px, 1fr));
  gap: var(--spacing-lg);
  margin-bottom: var(--spacing-xxl);
}

.module-card {
  background: var(--bg-card);
  border-radius: var(--radius-lg);
  padding: var(--spacing-xl);
  display: flex;
  align-items: center;
  gap: var(--spacing-lg);
  cursor: pointer;
  transition: all 0.2s;
  border: 1px solid var(--border);
  text-decoration: none;
  color: inherit;
  position: relative;
}

.module-card:hover {
  transform: translateY(-4px);
  box-shadow: var(--shadow-md);
  border-color: var(--primary);
}

.module-icon {
  background: var(--bg-app);
  width: 80px;
  height: 80px;
  border-radius: var(--radius-lg);
  display: grid;
  place-items: center;
  color: var(--primary);
}

.module-info h3 {
  font-size: 1.25rem;
  margin-bottom: 4px;
}

.module-info p {
  font-size: 0.9rem;
  color: var(--text-muted);
}

.arrow {
  margin-left: auto;
  color: var(--text-light);
}

/* Color Accents */
.listening .module-icon { background: #eff6ff; color: #3b82f6; }
.reading .module-icon { background: #ecfdf5; color: #10b981; }
.cloze .module-icon { background: #fffbeb; color: #f59e0b; }
.writing .module-icon { background: #f5f3ff; color: #8b5cf6; }
.current-affairs .module-icon { background: #eef2ff; color: #4f46e5; }

.headlines-box {
  margin-bottom: var(--spacing-lg);
  padding: var(--spacing-md);
  border-radius: var(--radius-md);
  background: var(--bg-app);
}

.headlines-box ul {
  margin: 8px 0 0;
  padding-left: 20px;
  color: var(--text-muted);
  line-height: 1.6;
}

/* Recent Section */
.recent-section {
  background: var(--bg-card);
  padding: var(--spacing-xl);
  border-radius: var(--radius-lg);
  border: 1px solid var(--border);
}

.section-header {
  margin-bottom: var(--spacing-md);
  padding-bottom: var(--spacing-sm);
  border-bottom: 1px solid var(--border);
}

.recent-list {
  display: flex;
  flex-direction: column;
  gap: 8px;
}

.recent-item {
  display: flex;
  align-items: center;
  gap: var(--spacing-md);
  padding: 12px 16px;
  background: var(--bg-app);
  border-radius: var(--radius-md);
  cursor: pointer;
  transition: background 0.2s;
}

.recent-item:hover {
  background: #f1f5f9;
}

.type-badge {
  padding: 4px 8px;
  border-radius: 4px;
  font-size: 0.75rem;
  font-weight: 700;
  text-transform: uppercase;
}

.type-badge.reading { background: #dcfce7; color: #166534; }
.type-badge.cloze { background: #fef3c7; color: #92400e; }

.recent-item .title {
  font-weight: 500;
  flex: 1;
}

.recent-item .score {
  font-weight: 700;
  color: var(--primary);
}

.status-pending {
  color: var(--text-muted);
  font-size: 0.85rem;
}

.recent-item .date {
  color: var(--text-light);
  font-size: 0.85rem;
}

/* List View */
.practice-grid {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(300px, 1fr));
  gap: var(--spacing-lg);
}

.practice-card {
  background: var(--bg-card);
  padding: var(--spacing-lg);
  border-radius: var(--radius-lg);
  border: 1px solid var(--border);
  cursor: pointer;
  transition: all 0.2s;
}

.practice-card:hover {
  border-color: var(--primary);
  box-shadow: var(--shadow-sm);
}

.card-meta {
  display: flex;
  justify-content: space-between;
  margin-bottom: var(--spacing-sm);
}

.badge {
  padding: 4px 10px;
  background: var(--bg-app);
  border-radius: var(--radius-full);
  font-size: 0.75rem;
  font-weight: 700;
  color: var(--text-muted);
}

.practice-card h3 {
  font-size: 1.15rem;
  margin-bottom: 8px;
}

.topic {
  color: var(--text-muted);
  font-size: 0.9rem;
  margin-bottom: var(--spacing-md);
}

.card-footer {
  display: flex;
  justify-content: space-between;
  align-items: center;
  padding-top: var(--spacing-sm);
  border-top: 1px solid var(--bg-app);
}

.score { color: var(--success, #10b981); font-weight: 700; }
.pending { color: var(--text-light); font-size: 0.85rem; }

/* Generate View */
.generate-card {
  background: var(--bg-card);
  padding: var(--spacing-xl);
  border-radius: var(--radius-lg);
  border: 1px solid var(--border);
  max-width: 800px;
}

.form-grid {
  display: grid;
  grid-template-columns: 1fr 1fr;
  gap: var(--spacing-lg);
}

.form-group {
  display: flex;
  flex-direction: column;
  gap: 8px;
}

.form-group label { font-weight: 600; font-size: 0.9rem; }

.form-group input, .form-group select {
  padding: 12px;
  border-radius: var(--radius-md);
  border: 1px solid var(--border);
  background: var(--bg-input);
}

.generate-actions {
  display: flex;
  gap: var(--spacing-md);
  margin-top: var(--spacing-xl);
  justify-content: flex-end;
}

/* Player View */
.player-view {
  height: calc(100vh - 120px);
}

.player-layout {
  display: grid;
  grid-template-columns: 1fr 400px;
  gap: var(--spacing-lg);
  height: 100%;
}

.passage-pane {
  background: var(--bg-card);
  border-radius: var(--radius-lg);
  border: 1px solid var(--border);
  display: flex;
  flex-direction: column;
  overflow: hidden;
}

.pane-header {
  padding: var(--spacing-lg);
  border-bottom: 1px solid var(--border);
  display: flex;
  align-items: center;
  gap: var(--spacing-md);
}

.title-area h2 { font-size: 1.25rem; }

.passage-content {
  padding: var(--spacing-xl);
  overflow-y: auto;
  flex: 1;
}

.text-body {
  font-size: 1.15rem;
  line-height: 1.8;
  color: var(--text-main);
  margin-bottom: var(--spacing-xxl);
}

.cloze-mode {
  letter-spacing: 0.5px;
}

.translation-area {
  border-top: 1px solid var(--border);
  padding-top: var(--spacing-lg);
}

.translation-content {
  margin-top: var(--spacing-md);
  color: var(--text-muted);
  line-height: 1.6;
}

.questions-pane {
  background: var(--bg-card);
  border-radius: var(--radius-lg);
  border: 1px solid var(--border);
  display: flex;
  flex-direction: column;
  height: 100%;
}

.questions-scroll {
  flex: 1;
  overflow-y: auto;
  padding: var(--spacing-lg);
  display: flex;
  flex-direction: column;
  gap: var(--spacing-xl);
}

.question-item {
  display: flex;
  flex-direction: column;
  gap: var(--spacing-md);
  padding-bottom: var(--spacing-lg);
  border-bottom: 1px solid var(--bg-app);
}

.question-prompt {
  font-weight: 700;
  font-size: 1rem;
  line-height: 1.5;
}

.q-num { color: var(--primary); margin-right: 8px; }

.options-grid {
  display: flex;
  flex-direction: column;
  gap: 10px;
}

.option-btn {
  display: flex;
  align-items: center;
  gap: 12px;
  padding: 12px 16px;
  border-radius: var(--radius-md);
  background: var(--bg-app);
  border: 1px solid transparent;
  text-align: left;
  transition: all 0.2s;
}

.opt-idx {
  width: 28px;
  height: 28px;
  border-radius: 50%;
  background: white;
  display: grid;
  place-items: center;
  font-weight: 800;
  font-size: 0.85rem;
}

.option-btn:hover:not(:disabled) {
  background: #f1f5f9;
  border-color: var(--primary-light);
}

.option-btn.active {
  background: var(--primary-light);
  border-color: var(--primary);
  color: var(--primary);
}

.option-btn.correct {
  background: #ecfdf5;
  border-color: #10b981;
  color: #065f46;
}

.option-btn.wrong {
  background: #fef2f2;
  border-color: #ef4444;
  color: #991b1b;
}

.explanation-box {
  background: #f8fafc;
  padding: 12px;
  border-radius: var(--radius-md);
  font-size: 0.9rem;
}

.explanation { margin-top: 4px; color: var(--text-muted); }

.pane-footer {
  padding: var(--spacing-lg);
  border-top: 1px solid var(--border);
  background: #fafafa;
}

.score-summary {
  display: flex;
  align-items: center;
  gap: var(--spacing-lg);
}

.score-circle {
  width: 70px;
  height: 70px;
  border-radius: 50%;
  background: var(--primary);
  color: white;
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
}

.score-circle .num { font-size: 1.75rem; font-weight: 800; line-height: 1; }
.score-circle .label { font-size: 0.7rem; font-weight: 700; text-transform: uppercase; }

.details p { margin-bottom: 2px; }

.full-btn {
  width: 100%;
  padding: 14px;
  font-size: 1.1rem;
}

/* Common */
.icon-btn {
  width: 40px;
  height: 40px;
  border-radius: 10px;
  background: var(--bg-app);
  display: grid;
  place-items: center;
}

.btn {
  display: inline-flex;
  align-items: center;
  gap: 8px;
  padding: 10px 20px;
  border-radius: var(--radius-md);
  font-weight: 700;
  cursor: pointer;
}

.btn.primary { background: var(--primary); color: white; }
.btn.secondary { background: var(--bg-input); color: var(--text-main); }
.btn:disabled { opacity: 0.6; cursor: not-allowed; }

.empty-state, .loading-state {
  padding: 80px 0;
  text-align: center;
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: var(--spacing-md);
  color: var(--text-muted);
}

.spin { animation: spin 1s linear infinite; }
@keyframes spin { to { transform: rotate(360deg); } }

.fade-in { animation: fadeIn 0.3s ease; }
@keyframes fadeIn { from { opacity: 0; transform: translateY(10px); } to { opacity: 1; transform: translateY(0); } }

@media (max-width: 1024px) {
  .player-layout { grid-template-columns: 1fr; height: auto; }
  .player-view { height: auto; }
}

@media (max-width: 600px) {
  .form-grid { grid-template-columns: 1fr; }
}
@media (max-width: 767px) {
  .practice-center { max-width: 100%; }
  .page-header {
    margin-bottom: 14px;
    gap: 8px;
    flex-wrap: wrap;
  }
  .page-header h1 { font-size: 1.3rem; line-height: 1.25; margin-bottom: 2px; }
  .page-header p { font-size: 0.82rem; }
  .header-left { gap: 8px; flex-wrap: wrap; }

  .modules-grid {
    grid-template-columns: repeat(2, 1fr);
    gap: 10px;
    margin-bottom: 18px;
  }
  .module-card {
    padding: 12px;
    gap: 10px;
    border-radius: 14px;
    flex-direction: column;
    align-items: flex-start;
    text-align: left;
  }
  .module-icon {
    width: 44px;
    height: 44px;
    border-radius: 12px;
  }
  .module-icon svg { width: 22px; height: 22px; }
  .module-info h3 { font-size: 0.92rem; margin-bottom: 2px; }
  .module-info p { font-size: 0.72rem; line-height: 1.4; }
  .arrow { display: none; }

  .headlines-box {
    margin-bottom: 12px;
    padding: 10px;
  }
  .headlines-box ul { padding-left: 16px; font-size: 0.85rem; }

  .recent-section {
    padding: 14px;
    border-radius: 14px;
  }
  .section-header h2 { font-size: 1rem; }
  .recent-item {
    padding: 10px 12px;
    gap: 10px;
    flex-wrap: wrap;
  }
  .type-badge { font-size: 0.65rem; padding: 3px 6px; }
  .recent-item .title { font-size: 0.85rem; }
  .recent-item .date { font-size: 0.72rem; }

  .practice-grid { grid-template-columns: 1fr; gap: 10px; }
  .practice-card { padding: 14px; border-radius: 14px; }
  .practice-card h3 { font-size: 1rem; }
  .topic { font-size: 0.82rem; margin-bottom: 10px; }

  .generate-card {
    padding: 14px;
    border-radius: 14px;
    max-width: 100%;
  }
  .form-grid { grid-template-columns: 1fr; gap: 12px; }
  .form-group label { font-size: 0.82rem; }
  .form-group input, .form-group select { padding: 10px; }
  .generate-actions {
    margin-top: 14px;
    flex-direction: column-reverse;
    gap: 8px;
  }
  .generate-actions .btn { width: 100%; }

  /* Player view */
  .player-view { height: auto; }
  .player-layout {
    grid-template-columns: 1fr;
    gap: 12px;
    height: auto;
  }
  .pane-header { padding: 12px; gap: 8px; flex-wrap: wrap; }
  .title-area h2 { font-size: 1rem; }
  .passage-content { padding: 14px; }
  .text-body { font-size: 1rem; line-height: 1.7; margin-bottom: 16px; }

  .questions-scroll {
    padding: 12px;
    gap: 14px;
  }
  .question-prompt { font-size: 0.92rem; }
  .options-grid { gap: 8px; }
  .option-btn {
    padding: 9px 10px;
    gap: 8px;
    font-size: 0.88rem;
  }
  .opt-idx { width: 22px; height: 22px; font-size: 0.75rem; }
  .explanation-box { padding: 8px 10px; font-size: 0.82rem; }

  .pane-footer { padding: 12px; }
  .score-summary { gap: 12px; flex-wrap: wrap; }
  .score-circle { width: 54px; height: 54px; }
  .score-circle .num { font-size: 1.2rem; }
  .score-circle .label { font-size: 0.6rem; }
  .full-btn { padding: 11px; font-size: 0.95rem; }

  .icon-btn { width: 34px; height: 34px; }
  .icon-btn svg { width: 16px; height: 16px; }
  .btn { padding: 8px 12px; font-size: 0.85rem; gap: 6px; }
  .empty-state, .loading-state { padding: 48px 0; }
}

@media (max-width: 400px) {
  .modules-grid { grid-template-columns: 1fr; }
}
</style>
