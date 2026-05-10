<template>
  <div class="libraries-page">
    <header class="page-header">
      <div>
        <h1>单词界面</h1>
        <p>管理词库、个人单词和按日期测试已学习单词。</p>
      </div>
      <button @click="refreshActiveView" class="icon-action" title="刷新">
        <RefreshCw :size="18" :class="{ spinning: loading }" />
      </button>
    </header>

    <div class="view-tabs">
      <button :class="{ active: activeView === 'libraries' }" @click="activeView = 'libraries'">
        <LibraryIcon :size="16" />
        <span>所有词库</span>
      </button>
      <button :class="{ active: activeView === 'personal' }" @click="openPersonalWords">
        <ListOrdered :size="16" />
        <span>个人词库</span>
      </button>
      <button :class="{ active: activeView === 'test' }" @click="activeView = 'test'">
        <ClipboardCheck :size="16" />
        <span>单词测试</span>
      </button>
    </div>

    <section v-if="activeView === 'libraries'">
      <div class="library-toolbar">
        <button class="btn primary" :disabled="submitting" @click="rebuildAggregateLibrary">
          <RefreshCw :size="18" :class="{ spinning: submitting }" />
          <span>刷新综合去重词库</span>
        </button>
        <p>综合词库会合并所有词库，按英文去重，并标记初级、中级、高级、研阶、极阶。</p>
      </div>

      <div v-if="loading && !libraries.length" class="loading-state">
        <div class="loader-large"></div>
        <p>加载中...</p>
      </div>

      <div v-else class="libraries-grid">
        <div v-for="lib in libraries" :key="lib.id" class="library-card">
          <div class="library-info">
            <div class="library-icon">
              <BookText :size="24" />
            </div>
            <div class="library-details">
              <h3>{{ lib.name }}</h3>
              <p class="source">{{ lib.sourceFile }}</p>
              <span v-if="lib.isAggregate" class="aggregate-badge">综合去重</span>
            </div>
          </div>

          <div class="progress-section">
            <div class="progress-labels">
              <span>{{ lib.learnedWords }} 已学习</span>
              <span>{{ lib.totalWords }} 总数</span>
            </div>
            <div class="progress-bar-container">
              <div class="progress-bar" :style="{ width: progressWidth(lib) }"></div>
            </div>
            <p class="remaining">{{ lib.remainingWords }} 个未学习</p>
          </div>

          <div class="card-actions">
            <button @click="openWordsModal(lib)" class="btn secondary">
              <Search :size="18" />
              <span>查看单词</span>
            </button>
            <button @click="openDrawModal(lib)" class="btn secondary">
              <Dices :size="18" />
              <span>随机抽词</span>
            </button>
            <button @click="openAiSelectModal(lib)" class="btn primary">
              <Sparkles :size="18" />
              <span>AI 选词</span>
            </button>
          </div>
        </div>
      </div>
    </section>

    <section v-else-if="activeView === 'personal'" class="panel">
      <div class="panel-toolbar">
        <div>
          <h2>个人词库</h2>
          <p>这里显示你已经生成或抽取过的所有单词，每次测试错误都会累计错误次数。</p>
        </div>
        <div class="toolbar-controls">
          <select v-model="personalSort" @change="fetchPersonalWords">
            <option value="alpha">按英文首字母</option>
            <option value="errors">按错误次数</option>
          </select>
        </div>
      </div>

      <div v-if="loadingPersonal" class="loading-state compact">
        <div class="loader-large"></div>
      </div>
      <div v-else-if="personalWords.length === 0" class="empty-state">还没有个人单词。</div>
      <div v-else class="personal-list">
        <div v-for="word in personalWords" :key="word.id" class="personal-row">
          <div class="word-main">
            <strong>{{ word.english }}</strong>
            <p class="definition">{{ word.chinese }}</p>
          </div>
          <div class="word-meta">
            <span>{{ word.libraryName }}</span>
            <span class="error-pill" :class="{ danger: word.errorCount > 0 }">错 {{ word.errorCount }}</span>
          </div>
        </div>
      </div>
    </section>

    <section v-else class="panel test-panel">
      <div class="panel-toolbar">
        <div>
          <h2>按日期测试</h2>
          <p>默认今天，可添加多个日期。每轮答错的单词会继续进入下一轮，直到没有错误。</p>
        </div>
        <button class="btn primary" :disabled="submitting || testRunning" @click="loadTestWords">
          <ClipboardCheck :size="18" />
          <span>开始测试</span>
        </button>
        <button class="btn secondary" :disabled="submitting || testRunning" @click="toggleTestWordBank">
          <EyeOff v-if="showTestWordBank" :size="18" />
          <Eye v-else :size="18" />
          <span>{{ showTestWordBank ? '隐藏词库' : '显示词库' }}</span>
        </button>
      </div>

      <div class="date-picker-row">
        <input v-model="dateInput" type="date" />
        <button class="btn secondary" @click="addTestDate">
          <Plus :size="16" />
          <span>添加日期</span>
        </button>
        <div class="date-chips">
          <button v-for="day in testDates" :key="day" class="date-chip" @click="removeTestDate(day)">
            {{ day }}
            <X :size="14" />
          </button>
        </div>
      </div>

      <div v-if="testMessage" class="notice">{{ testMessage }}</div>

      <div v-if="showTestWordBank" class="test-word-bank">
        <div class="bank-header">
          <strong>所选日期词库</strong>
          <span>{{ testWords.length }} 个单词</span>
        </div>
        <div v-if="submitting && testWords.length === 0" class="loading-state compact">
          <div class="loader-large"></div>
        </div>
        <div v-else-if="testWords.length === 0" class="empty-state compact">选择的日期没有学习单词。</div>
        <div v-else class="bank-list">
          <div v-for="word in testWords" :key="word.id" class="bank-row">
            <div>
              <strong>{{ word.english }}</strong>
              <p class="definition">{{ word.chinese }}</p>
            </div>
            <span class="error-pill" :class="{ danger: word.errorCount > 0 }">错 {{ word.errorCount }}</span>
          </div>
        </div>
      </div>

      <div v-if="currentTestWord" class="test-card">
        <div class="test-status">
          <span>第 {{ testRound }} 轮</span>
          <span>{{ currentTestIndex + 1 }} / {{ currentRoundWords.length }}</span>
        </div>
        <h3>{{ currentTestWord.english }}</h3>
        <p class="definition hidden-answer" :class="{ revealed: showAnswer }">{{ currentTestWord.chinese }}</p>
        <div class="test-actions">
          <button class="btn secondary" @click="showAnswer = true">显示答案</button>
          <button class="btn danger" @click="answerCurrent(false)">错误</button>
          <button class="btn success" @click="answerCurrent(true)">正确</button>
        </div>
      </div>

      <div v-else-if="testCompleted" class="completion-card">
        <CheckCircle :size="44" />
        <h3>测试完成</h3>
        <p>总共测试 {{ originalTestCount }} 个单词，已经全部答对。</p>
      </div>
    </section>

    <div v-if="activeModal === 'draw'" class="modal-overlay" @click.self="closeModal">
      <div class="modal-content fade-in">
        <div class="modal-header">
          <h2>随机抽词</h2>
          <button @click="closeModal" class="close-btn"><X :size="20" /></button>
        </div>
        <div class="modal-body">
          <p>词库：<strong>{{ selectedLibrary?.name }}</strong></p>
          <div class="form-group">
            <label>抽取数量 (1-200)</label>
            <input type="number" v-model.number="drawForm.count" min="1" max="200" class="modal-input" />
          </div>
          <div v-if="selectedLibrary?.isAggregate" class="form-group">
            <label>抽取方式</label>
            <div class="segmented">
              <button type="button" :class="{ active: drawForm.mode === 'random' }" @click="drawForm.mode = 'random'">全随机</button>
              <button type="button" :class="{ active: drawForm.mode === 'difficulty' }" @click="drawForm.mode = 'difficulty'">按难度</button>
            </div>
          </div>
          <div v-if="selectedLibrary?.isAggregate && drawForm.mode === 'difficulty'" class="form-group">
            <label>难度，可多选</label>
            <div class="difficulty-grid">
              <label v-for="item in difficultyOptions" :key="item.level" class="difficulty-check">
                <input type="checkbox" :value="item.level" v-model="drawForm.difficultyLevels" />
                <span>{{ item.name }}</span>
              </label>
            </div>
          </div>
        </div>
        <div class="modal-footer">
          <button @click="closeModal" class="btn text">取消</button>
          <button @click="handleDraw" :disabled="submitting" class="btn primary">
            <span v-if="!submitting">立即抽取</span>
            <span v-else class="loader"></span>
          </button>
        </div>
      </div>
    </div>

    <div v-if="activeModal === 'ai'" class="modal-overlay" @click.self="closeModal">
      <div class="modal-content fade-in">
        <div class="modal-header">
          <h2>AI 选词</h2>
          <button @click="closeModal" class="close-btn"><X :size="20" /></button>
        </div>
        <div class="modal-body">
          <p>词库：<strong>{{ selectedLibrary?.name }}</strong></p>
          <div class="form-grid">
            <div class="form-group">
              <label>数量 (1-100)</label>
              <input type="number" v-model.number="aiForm.count" min="1" max="100" class="modal-input" />
            </div>
            <div class="form-group">
              <label>难度</label>
              <select v-model.number="aiForm.difficultyLevel" class="modal-input">
                <option :value="1">基础</option>
                <option :value="2">初级</option>
                <option :value="3">中级</option>
                <option :value="4">高级</option>
              </select>
            </div>
          </div>
          <div class="form-group">
            <label>主题</label>
            <input type="text" v-model="aiForm.topic" placeholder="例如 technology, travel" class="modal-input" />
          </div>
          <div class="form-group">
            <label>输出模式</label>
            <select v-model="aiForm.outputMode" class="modal-input">
              <option value="both">文章 + 对话</option>
              <option value="article">仅文章</option>
              <option value="dialogue">仅对话</option>
            </select>
          </div>
        </div>
        <div class="modal-footer">
          <button @click="closeModal" class="btn text">取消</button>
          <button @click="handleAiSelect" :disabled="submitting" class="btn primary">
            <span v-if="!submitting">生成预览</span>
            <span v-else class="loader"></span>
          </button>
        </div>
      </div>
    </div>

    <div v-if="activeModal === 'words'" class="modal-overlay" @click.self="closeModal">
      <div class="modal-content fade-in result-modal">
        <div class="modal-header">
          <h2>{{ selectedLibrary?.name }} - 所有单词</h2>
          <button @click="closeModal" class="close-btn"><X :size="20" /></button>
        </div>
        <div class="modal-body">
          <div class="search-row">
            <Search :size="18" />
            <input v-model="libraryWordSearch" type="search" placeholder="搜索英文或中文" />
          </div>
          <div class="bank-header">
            <strong>已加载 {{ libraryWords.length }} 个</strong>
            <span>{{ libraryWordsHasMore ? '向下滚动继续加载' : '已到底' }}</span>
          </div>
          <div v-if="loadingLibraryWords" class="loading-state compact">
            <div class="loader-large"></div>
          </div>
          <div v-else-if="libraryWords.length === 0" class="empty-state compact">没有匹配的单词。</div>
          <div v-else class="bank-list library-words-list" @scroll="handleLibraryWordsScroll">
            <div v-for="word in libraryWords" :key="word.id" class="bank-row">
              <div>
                <strong>{{ word.english }}</strong>
                <p class="definition">{{ word.chinese }}</p>
              </div>
              <span v-if="word.difficultyName" class="difficulty-pill">{{ word.difficultyName }}</span>
            </div>
          </div>
        </div>
      </div>
    </div>

    <div v-if="drawnWordsResult" class="modal-overlay" @click.self="drawnWordsResult = null">
      <div class="modal-content fade-in result-modal">
        <div class="modal-header">
          <h2>{{ aiPreview ? 'AI 选词预览' : '抽词完成' }}</h2>
          <button @click="drawnWordsResult = null" class="close-btn"><X :size="20" /></button>
        </div>
        <div class="modal-body">
          <div class="word-chips">
            <div v-for="word in drawnWordsResult.words" :key="word.id" class="word-chip">
              <span class="en">{{ word.english }}</span>
              <span class="zh">{{ word.chinese }}</span>
              <span v-if="word.exampleSentence" class="example-en">{{ word.exampleSentence }}</span>
              <span v-if="word.exampleTranslation" class="example-zh">{{ word.exampleTranslation }}</span>
            </div>
          </div>
        </div>
        <div class="modal-footer">
          <template v-if="aiPreview">
            <button @click="handleAiSelect" :disabled="submitting" class="btn secondary">
              <RefreshCw :size="16" :class="{ spinning: submitting }" />
              <span>重新生成</span>
            </button>
            <button @click="saveAiPreview" :disabled="submitting" class="btn primary">
              <span v-if="!submitting">保存到个人词库</span>
              <span v-else class="loader"></span>
            </button>
          </template>
          <router-link v-else to="/study" class="btn primary full">去学习</router-link>
        </div>
      </div>
    </div>
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted, reactive, ref, watch } from 'vue';
import api from '../api/client';
import type {
  AiSelectWordsResponse,
  DrawWordsResponse,
  Library,
  LibraryWord,
  LibraryWordsResponse,
  PersonalWord,
  PersonalWordsResponse,
  WordTestSubmitResponse,
  WordTestWord,
  WordTestWordsResponse,
} from '../types/api';
import {
  BookText,
  CheckCircle,
  ClipboardCheck,
  Dices,
  Eye,
  EyeOff,
  Library as LibraryIcon,
  ListOrdered,
  Plus,
  RefreshCw,
  Search,
  Sparkles,
  X,
} from 'lucide-vue-next';

const todayString = () => {
  const now = new Date();
  const year = now.getFullYear();
  const month = String(now.getMonth() + 1).padStart(2, '0');
  const day = String(now.getDate()).padStart(2, '0');
  return `${year}-${month}-${day}`;
};
const shuffleWords = (words: WordTestWord[]) => [...words].sort(() => Math.random() - 0.5);
const timezoneOffsetMinutes = () => -new Date().getTimezoneOffset();

const activeView = ref<'libraries' | 'personal' | 'test'>('libraries');
const libraries = ref<Library[]>([]);
const personalWords = ref<PersonalWord[]>([]);
const personalSort = ref<'alpha' | 'errors'>('alpha');
const loading = ref(true);
const loadingPersonal = ref(false);
const submitting = ref(false);
const activeModal = ref<'draw' | 'ai' | 'words' | null>(null);
const selectedLibrary = ref<Library | null>(null);
const drawnWordsResult = ref<DrawWordsResponse | AiSelectWordsResponse | null>(null);
const aiPreview = ref<AiSelectWordsResponse | null>(null);
const libraryWords = ref<LibraryWord[]>([]);
const libraryWordsTotal = ref(0);
const libraryWordsOffset = ref(0);
const libraryWordsHasMore = ref(false);
const libraryWordSearch = ref('');
const loadingLibraryWords = ref(false);
let libraryWordSearchTimer: number | undefined;

const dateInput = ref(todayString());
const testDates = ref<string[]>([todayString()]);
const testWords = ref<WordTestWord[]>([]);
const currentRoundWords = ref<WordTestWord[]>([]);
const currentTestIndex = ref(0);
const currentRoundWrongWords = ref<WordTestWord[]>([]);
const testRound = ref(1);
const showAnswer = ref(false);
const testMessage = ref('');
const testCompleted = ref(false);
const originalTestCount = ref(0);
const showTestWordBank = ref(false);

const difficultyOptions = [
  { level: 1, name: '初级' },
  { level: 2, name: '中级' },
  { level: 3, name: '高级' },
  { level: 4, name: '研阶' },
  { level: 5, name: '极阶' },
];

const drawForm = reactive<{
  count: number;
  mode: 'random' | 'difficulty';
  difficultyLevels: number[];
}>({
  count: 10,
  mode: 'random',
  difficultyLevels: [1, 2, 3, 4, 5],
});
const aiForm = reactive({
  count: 10,
  topic: '',
  outputMode: 'both',
  difficultyLevel: 2,
});

const testRunning = computed(() => currentRoundWords.value.length > 0 && !testCompleted.value);
const currentTestWord = computed(() => currentRoundWords.value[currentTestIndex.value] ?? null);

const progressWidth = (lib: Library) => {
  if (!lib.totalWords) return '0%';
  return `${Math.min(100, Math.round((lib.learnedWords / lib.totalWords) * 100))}%`;
};

const fetchLibraries = async () => {
  loading.value = true;
  try {
    libraries.value = await api.get<Library[]>('/api/libraries');
  } catch (err) {
    console.error(err);
  } finally {
    loading.value = false;
  }
};

const rebuildAggregateLibrary = async () => {
  submitting.value = true;
  try {
    await api.post<Library>('/api/libraries/aggregate/rebuild');
    await fetchLibraries();
  } catch (err: any) {
    alert(err.message || err);
  } finally {
    submitting.value = false;
  }
};

const fetchPersonalWords = async () => {
  loadingPersonal.value = true;
  try {
    const data = await api.get<PersonalWordsResponse>(`/api/words/personal?sort=${personalSort.value}&limit=1000`);
    personalWords.value = data.words;
  } catch (err: any) {
    alert(err.message || err);
  } finally {
    loadingPersonal.value = false;
  }
};

const fetchLibraryWords = async (reset = true) => {
  if (!selectedLibrary.value || loadingLibraryWords.value) return;
  loadingLibraryWords.value = true;
  try {
    const offset = reset ? 0 : libraryWordsOffset.value;
    const data = await api.get<LibraryWordsResponse>(
      `/api/libraries/${selectedLibrary.value.id}/words?q=${encodeURIComponent(libraryWordSearch.value)}&offset=${offset}&limit=100`,
    );
    libraryWordsTotal.value = data.total;
    libraryWordsOffset.value = data.nextOffset ?? (data.offset + data.words.length);
    libraryWordsHasMore.value = data.hasMore;
    libraryWords.value = reset ? data.words : [...libraryWords.value, ...data.words];
  } catch (err: any) {
    alert(err.message || err);
  } finally {
    loadingLibraryWords.value = false;
  }
};

const openWordsModal = async (lib: Library) => {
  selectedLibrary.value = lib;
  activeModal.value = 'words';
  libraryWordSearch.value = '';
  libraryWords.value = [];
  libraryWordsTotal.value = 0;
  libraryWordsOffset.value = 0;
  libraryWordsHasMore.value = false;
  await fetchLibraryWords(true);
};

const handleLibraryWordsScroll = async (event: Event) => {
  const target = event.target as HTMLElement;
  if (!libraryWordsHasMore.value || loadingLibraryWords.value) return;
  if (target.scrollTop + target.clientHeight >= target.scrollHeight - 40) {
    await fetchLibraryWords(false);
  }
};

const openPersonalWords = async () => {
  activeView.value = 'personal';
  await fetchPersonalWords();
};

const refreshActiveView = async () => {
  if (activeView.value === 'personal') {
    await fetchPersonalWords();
  } else {
    await fetchLibraries();
  }
};

const addTestDate = async () => {
  if (!dateInput.value || testDates.value.includes(dateInput.value)) return;
  testDates.value = [...testDates.value, dateInput.value].sort();
  if (showTestWordBank.value) {
    await fetchTestWordBank();
  }
};

const removeTestDate = async (day: string) => {
  testDates.value = testDates.value.filter(item => item !== day);
  if (testDates.value.length === 0) {
    testDates.value = [todayString()];
  }
  if (showTestWordBank.value) {
    await fetchTestWordBank();
  }
};

const loadTestWords = async () => {
  submitting.value = true;
  testMessage.value = '';
  testCompleted.value = false;
  try {
    const data = await api.post<WordTestWordsResponse>('/api/words/test', {
      days: testDates.value,
      timezoneOffsetMinutes: timezoneOffsetMinutes(),
    });
    if (data.words.length === 0) {
      resetTestState();
      testMessage.value = '选择的日期没有学习单词。';
      return;
    }
    testWords.value = data.words;
    originalTestCount.value = data.words.length;
    testRound.value = 1;
    startRound(data.words);
  } catch (err: any) {
    alert(err.message || err);
  } finally {
    submitting.value = false;
  }
};

const fetchTestWordBank = async () => {
  submitting.value = true;
  testMessage.value = '';
  try {
    const data = await api.post<WordTestWordsResponse>('/api/words/test', {
      days: testDates.value,
      timezoneOffsetMinutes: timezoneOffsetMinutes(),
    });
    testWords.value = data.words;
    if (data.words.length === 0) {
      testMessage.value = '选择的日期没有学习单词。';
    }
  } catch (err: any) {
    alert(err.message || err);
  } finally {
    submitting.value = false;
  }
};

const toggleTestWordBank = async () => {
  showTestWordBank.value = !showTestWordBank.value;
  if (showTestWordBank.value) {
    await fetchTestWordBank();
  }
};

const startRound = (words: WordTestWord[]) => {
  currentRoundWords.value = shuffleWords(words);
  currentRoundWrongWords.value = [];
  currentTestIndex.value = 0;
  showAnswer.value = false;
  testMessage.value = `第 ${testRound.value} 轮开始，共 ${words.length} 个单词。`;
};

const answerCurrent = async (isCorrect: boolean) => {
  const word = currentTestWord.value;
  if (!word) return;
  if (!isCorrect) {
    currentRoundWrongWords.value.push(word);
  }

  if (currentTestIndex.value < currentRoundWords.value.length - 1) {
    currentTestIndex.value += 1;
    showAnswer.value = false;
    return;
  }

  await finishRound();
};

const finishRound = async () => {
  submitting.value = true;
  try {
    await api.post<WordTestSubmitResponse>('/api/words/test/submit', {
      days: testDates.value,
      wordIds: currentRoundWords.value.map(word => word.id),
      incorrectWordIds: currentRoundWrongWords.value.map(word => word.id),
      roundNumber: testRound.value,
      timezoneOffsetMinutes: timezoneOffsetMinutes(),
    });

    if (currentRoundWrongWords.value.length === 0) {
      currentRoundWords.value = [];
      testCompleted.value = true;
      testMessage.value = '本轮没有错误，测试完成。';
      await fetchPersonalWords();
      return;
    }

    const nextWords = currentRoundWrongWords.value;
    testRound.value += 1;
    startRound(nextWords);
  } catch (err: any) {
    alert(err.message || err);
  } finally {
    submitting.value = false;
  }
};

const resetTestState = () => {
  testWords.value = [];
  currentRoundWords.value = [];
  currentRoundWrongWords.value = [];
  currentTestIndex.value = 0;
  originalTestCount.value = 0;
  testRound.value = 1;
  showAnswer.value = false;
  testCompleted.value = false;
};

const openDrawModal = (lib: Library) => {
  selectedLibrary.value = lib;
  drawForm.mode = 'random';
  drawForm.difficultyLevels = [1, 2, 3, 4, 5];
  activeModal.value = 'draw';
};

const openAiSelectModal = (lib: Library) => {
  selectedLibrary.value = lib;
  activeModal.value = 'ai';
  aiPreview.value = null;
};

const closeModal = () => {
  activeModal.value = null;
  libraryWords.value = [];
};

const handleDraw = async () => {
  if (!selectedLibrary.value) return;
  submitting.value = true;
  try {
    const difficultyLevels = selectedLibrary.value.isAggregate && drawForm.mode === 'difficulty'
      ? drawForm.difficultyLevels
      : null;
    const data = await api.post<DrawWordsResponse>(`/api/libraries/${selectedLibrary.value.id}/draw`, {
      count: drawForm.count,
      difficultyLevels,
    });
    drawnWordsResult.value = data;
    aiPreview.value = null;
    closeModal();
    await fetchLibraries();
  } catch (err: any) {
    alert(err.message || err);
  } finally {
    submitting.value = false;
  }
};

const handleAiSelect = async () => {
  if (!selectedLibrary.value) return;
  submitting.value = true;
  try {
    const data = await api.post<AiSelectWordsResponse>(`/api/libraries/${selectedLibrary.value.id}/ai-select`, aiForm);
    drawnWordsResult.value = data;
    aiPreview.value = data;
    closeModal();
  } catch (err: any) {
    alert(err.message || err);
  } finally {
    submitting.value = false;
  }
};

const saveAiPreview = async () => {
  if (!selectedLibrary.value || !aiPreview.value) return;
  submitting.value = true;
  try {
    const data = await api.post<AiSelectWordsResponse>(`/api/libraries/${selectedLibrary.value.id}/ai-select/save`, aiPreview.value);
    drawnWordsResult.value = data;
    aiPreview.value = null;
    selectedLibrary.value = null;
    await fetchLibraries();
  } catch (err: any) {
    alert(err.message || err);
  } finally {
    submitting.value = false;
  }
};

watch(libraryWordSearch, () => {
  if (activeModal.value !== 'words') return;
  window.clearTimeout(libraryWordSearchTimer);
  libraryWordSearchTimer = window.setTimeout(() => {
    libraryWordsOffset.value = 0;
    fetchLibraryWords(true);
  }, 250);
});

onMounted(fetchLibraries);
</script>

<style scoped>
.libraries-page {
  display: flex;
  flex-direction: column;
  gap: var(--spacing-lg);
}

.page-header,
.panel-toolbar {
  display: flex;
  justify-content: space-between;
  align-items: center;
  gap: var(--spacing-md);
}

.page-header h1,
.panel-toolbar h2 {
  margin-bottom: 4px;
}

.page-header p,
.panel-toolbar p {
  color: var(--text-muted);
  line-height: 1.6;
  text-indent: 2em;
}

.icon-action {
  background: white;
  width: 40px;
  height: 40px;
  border-radius: var(--radius-md);
  box-shadow: var(--shadow-sm);
  display: grid;
  place-items: center;
  color: var(--text-muted);
}

.spinning {
  animation: rotation 1s linear infinite;
}

.view-tabs {
  display: flex;
  gap: 8px;
  flex-wrap: wrap;
}

.view-tabs button {
  display: inline-flex;
  align-items: center;
  gap: 8px;
  padding: 9px 14px;
  border-radius: var(--radius-md);
  background: var(--bg-card);
  border: 1px solid var(--border);
  color: var(--text-muted);
  font-weight: 700;
}

.view-tabs button.active {
  color: var(--primary);
  border-color: var(--primary);
  background: var(--primary-light);
}

.library-toolbar {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: var(--spacing-md);
  margin-bottom: var(--spacing-lg);
  padding: 12px 14px;
  background: var(--bg-card);
  border: 1px solid var(--border);
  border-radius: var(--radius-lg);
}

.library-toolbar p {
  color: var(--text-muted);
  font-size: 0.9rem;
  line-height: 1.5;
  text-indent: 2em;
}

.libraries-grid {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(320px, 1fr));
  gap: var(--spacing-lg);
}

.library-card,
.panel,
.test-card,
.completion-card {
  background: var(--bg-card);
  padding: var(--spacing-lg);
  border-radius: var(--radius-lg);
  border: 1px solid var(--border);
  box-shadow: var(--shadow-sm);
}

.library-card {
  display: flex;
  flex-direction: column;
  gap: var(--spacing-lg);
}

.library-info {
  display: flex;
  gap: var(--spacing-md);
  align-items: center;
}

.library-icon {
  width: 50px;
  height: 50px;
  background: var(--primary-light);
  color: var(--primary);
  border-radius: var(--radius-md);
  display: grid;
  place-items: center;
}

.library-details h3 {
  font-size: 1.1rem;
  margin-bottom: 2px;
}

.source {
  font-size: 0.8rem;
  color: var(--text-light);
}

.aggregate-badge,
.difficulty-pill {
  display: inline-flex;
  align-items: center;
  width: max-content;
  padding: 4px 8px;
  border-radius: var(--radius-full);
  background: #ecfdf5;
  color: #047857;
  font-size: 0.75rem;
  font-weight: 800;
}

.progress-section {
  display: flex;
  flex-direction: column;
  gap: var(--spacing-xs);
}

.progress-labels,
.test-status {
  display: flex;
  justify-content: space-between;
  font-size: 0.85rem;
  font-weight: 600;
}

.progress-bar-container {
  height: 8px;
  background: var(--bg-app);
  border-radius: var(--radius-full);
  overflow: hidden;
}

.progress-bar {
  height: 100%;
  background: var(--primary);
  transition: width 0.3s ease;
}

.remaining {
  font-size: 0.75rem;
  color: var(--text-muted);
  text-align: right;
}

.card-actions,
.test-actions {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(120px, 1fr));
  gap: var(--spacing-md);
  margin-top: auto;
}

.test-actions {
  grid-template-columns: 1fr 1fr 1fr;
}

.btn {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: var(--spacing-sm);
  padding: 10px 14px;
  border-radius: var(--radius-md);
  font-weight: 700;
  font-size: 0.9rem;
}

.btn.primary { background: var(--primary); color: white; }
.btn.secondary { background: var(--primary-light); color: var(--primary); }
.btn.text { background: transparent; color: var(--text-muted); }
.btn.danger { background: #fee2e2; color: #991b1b; }
.btn.success { background: #dcfce7; color: #166534; }
.btn.full { width: 100%; padding: 14px; }
.btn:disabled { opacity: 0.6; cursor: not-allowed; }

.toolbar-controls select,
.date-picker-row input,
.modal-input {
  padding: 10px 12px;
  border-radius: var(--radius-md);
  border: 1px solid var(--border);
  background: var(--bg-input);
}

.personal-list {
  display: flex;
  flex-direction: column;
  gap: 10px;
  margin-top: var(--spacing-lg);
}

.personal-row {
  display: grid;
  grid-template-columns: 1fr auto;
  gap: var(--spacing-md);
  align-items: center;
  padding: 12px 14px;
  border: 1px solid var(--border);
  border-radius: var(--radius-md);
  background: var(--bg-app);
}

.definition {
  color: var(--text-muted);
  line-height: 1.55;
  text-indent: 2em;
}

.word-meta {
  display: flex;
  align-items: center;
  gap: 10px;
  color: var(--text-light);
  font-size: 0.82rem;
}

.error-pill {
  padding: 4px 8px;
  border-radius: var(--radius-full);
  background: #eef2ff;
  color: #3730a3;
  font-weight: 800;
}

.error-pill.danger {
  background: #fee2e2;
  color: #991b1b;
}

.date-picker-row {
  display: flex;
  align-items: center;
  gap: 10px;
  flex-wrap: wrap;
  margin-top: var(--spacing-lg);
}

.date-chips {
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
}

.date-chip {
  display: inline-flex;
  align-items: center;
  gap: 6px;
  padding: 7px 9px;
  border-radius: var(--radius-full);
  background: var(--bg-app);
  border: 1px solid var(--border);
  color: var(--text-muted);
}

.notice {
  margin-top: var(--spacing-md);
  padding: 10px 12px;
  border-radius: var(--radius-md);
  background: #eff6ff;
  color: #1d4ed8;
  font-weight: 600;
}

.test-word-bank {
  margin-top: var(--spacing-md);
  border: 1px solid var(--border);
  border-radius: var(--radius-lg);
  overflow: hidden;
  background: var(--bg-card);
}

.bank-header {
  display: flex;
  justify-content: space-between;
  align-items: center;
  gap: 12px;
  padding: 12px 14px;
  border-bottom: 1px solid var(--border);
  background: var(--bg-app);
}

.bank-header span {
  color: var(--text-muted);
  font-size: 0.85rem;
  font-weight: 700;
}

.bank-list {
  display: flex;
  flex-direction: column;
  max-height: 360px;
  overflow-y: auto;
}

.bank-row {
  display: grid;
  grid-template-columns: 1fr auto;
  gap: var(--spacing-md);
  align-items: center;
  padding: 12px 14px;
  border-bottom: 1px solid var(--border);
}

.bank-row:last-child {
  border-bottom: 0;
}

.test-card {
  margin-top: var(--spacing-lg);
  display: flex;
  flex-direction: column;
  gap: var(--spacing-lg);
}

.test-card h3 {
  font-size: 2rem;
  text-align: center;
}

.hidden-answer {
  min-height: 80px;
  padding: 14px;
  border-radius: var(--radius-md);
  background: var(--bg-app);
  filter: blur(5px);
  user-select: none;
}

.hidden-answer.revealed {
  filter: none;
  user-select: auto;
}

.completion-card {
  margin-top: var(--spacing-lg);
  text-align: center;
  color: var(--success);
}

.completion-card p {
  color: var(--text-muted);
}

.loading-state,
.empty-state {
  padding: 60px 0;
  text-align: center;
  color: var(--text-muted);
}

.loading-state.compact {
  padding: 24px 0;
}

.empty-state.compact {
  padding: 24px 0;
}

.loader,
.loader-large {
  border: 2px solid currentColor;
  border-bottom-color: transparent;
  border-radius: 50%;
  display: inline-block;
  animation: rotation 1s linear infinite;
}

.loader { width: 18px; height: 18px; color: white; }
.loader-large { width: 28px; height: 28px; color: var(--primary); }

.modal-overlay {
  position: fixed;
  inset: 0;
  background: rgba(0, 0, 0, 0.5);
  display: grid;
  place-items: center;
  z-index: 100;
  padding: var(--spacing-lg);
  backdrop-filter: blur(4px);
}

.modal-content {
  background: var(--bg-card);
  width: 100%;
  max-width: 520px;
  border-radius: var(--radius-lg);
  box-shadow: var(--shadow-lg);
  overflow: hidden;
}

.modal-header,
.modal-footer {
  padding: var(--spacing-lg);
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: var(--spacing-md);
  border-bottom: 1px solid var(--border);
}

.modal-footer {
  border-top: 1px solid var(--border);
  border-bottom: 0;
  justify-content: flex-end;
}

.modal-body {
  padding: var(--spacing-lg);
  display: flex;
  flex-direction: column;
  gap: var(--spacing-lg);
}

.close-btn {
  background: transparent;
  color: var(--text-light);
}

.form-group {
  display: flex;
  flex-direction: column;
  gap: 8px;
}

.form-group label {
  font-weight: 700;
  font-size: 0.85rem;
}

.form-grid {
  display: grid;
  grid-template-columns: 1fr 1fr;
  gap: var(--spacing-md);
}

.segmented {
  display: grid;
  grid-template-columns: 1fr 1fr;
  gap: 8px;
}

.segmented button {
  padding: 10px 12px;
  border: 1px solid var(--border);
  border-radius: var(--radius-md);
  background: var(--bg-app);
  font-weight: 800;
  color: var(--text-muted);
}

.segmented button.active {
  border-color: var(--primary);
  background: var(--primary-light);
  color: var(--primary);
}

.difficulty-grid {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(92px, 1fr));
  gap: 8px;
}

.difficulty-check {
  display: flex;
  align-items: center;
  gap: 6px;
  padding: 9px 10px;
  border: 1px solid var(--border);
  border-radius: var(--radius-md);
  background: var(--bg-app);
  font-weight: 700;
}

.search-row {
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 10px 12px;
  border: 1px solid var(--border);
  border-radius: var(--radius-md);
  background: var(--bg-input);
}

.search-row input {
  flex: 1;
  border: 0;
  outline: 0;
  background: transparent;
}

.library-words-list {
  max-height: 52vh;
}

.result-modal {
  max-width: 680px;
}

.word-chips {
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
  max-height: 50vh;
  overflow-y: auto;
}

.word-chip {
  background: var(--bg-app);
  padding: 8px 12px;
  border-radius: var(--radius-md);
  display: flex;
  flex-direction: column;
  gap: 3px;
  border: 1px solid var(--border);
}

.word-chip .en {
  font-weight: 800;
}

.word-chip .zh,
.example-zh {
  color: var(--text-muted);
  font-size: 0.78rem;
  line-height: 1.45;
  text-indent: 2em;
}

.example-en {
  font-size: 0.78rem;
  line-height: 1.45;
}

.fade-in {
  animation: fadeIn 0.2s ease;
}

@keyframes rotation {
  to { transform: rotate(360deg); }
}

@keyframes fadeIn {
  from { opacity: 0; transform: translateY(8px); }
  to { opacity: 1; transform: translateY(0); }
}

@media (max-width: 767px) {
  .page-header,
  .panel-toolbar,
  .library-toolbar,
  .personal-row {
    align-items: stretch;
    flex-direction: column;
  }

  .libraries-grid,
  .card-actions,
  .test-actions,
  .form-grid {
    grid-template-columns: 1fr;
  }

  .library-card,
  .panel,
  .test-card,
  .completion-card {
    padding: 14px;
    border-radius: 14px;
  }

  .test-card h3 {
    font-size: 1.6rem;
  }

  .word-meta {
    justify-content: space-between;
  }

  .modal-overlay {
    padding: 8px;
  }

  .modal-header,
  .modal-body,
  .modal-footer {
    padding: 14px;
  }
}
</style>
