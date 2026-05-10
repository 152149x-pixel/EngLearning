<template>
  <div class="study-page">
    <!-- List View -->
    <div v-if="viewMode === 'list'" class="list-container fade-in">
      <header class="page-header">
        <div>
          <h1>{{ $t('study.title') }}</h1>
          <p>{{ $t('study.subtitle') }}</p>
        </div>
        <div class="header-actions">
          <button @click="showCalendar = !showCalendar" class="btn secondary">
            <CalendarIcon :size="18" />
            <span>{{ selectedDate }}</span>
          </button>
          <button @click="viewMode = 'generate'" class="btn primary">
            <Plus :size="18" />
            <span>{{ $t('study.generateBtn') }}</span>
          </button>
        </div>
      </header>

      <div v-if="showCalendar" class="calendar-overlay fade-in" @click.self="showCalendar = false">
        <div class="calendar-modal">
          <StudyCalendar 
            :word-counts="wordCounts" 
            :selected-date="selectedDate" 
            @select-date="handleSelectDate" 
          />
        </div>
      </div>

      <div v-if="loading" class="loading-state">
        <div class="loader-large"></div>
        <p>{{ $t('common.loading') }}</p>
      </div>

      <div v-else-if="timelineDates.length === 0" class="empty-state">
        <BookOpen :size="48" />
        <h3>{{ $t('study.emptyState') }}</h3>
        <p>{{ $t('study.emptyState') }}</p>
        <button @click="viewMode = 'generate'" class="btn primary">{{ $t('common.submit') }}</button>
      </div>

      <div v-else class="timeline-container">
        <!-- No Content Hint -->
        <div v-if="showNoContentHint" class="info-banner fade-in">
          <Info :size="20" />
          <div class="banner-content">
            <p><strong>今天还未生成内容。</strong> 正在为您展示最近一天的学习记录。</p>
            <button @click="viewMode = 'generate'" class="btn-link">立即生成今日内容</button>
          </div>
        </div>

        <div v-for="day in filteredTimeline" :key="day.dateStr" class="timeline-day fade-in">
          <div class="timeline-header">
            <div class="timeline-dot"></div>
            <h2 class="timeline-date">
              <span class="day-text">{{ day.isToday ? '今天' : day.dateDisplay }}</span>
            </h2>
          </div>
          
          <div class="timeline-content">
            <!-- Daily Words Section -->
            <div v-if="day.words.length > 0" class="daily-words-section">
              <h3 class="section-title-sm">{{ $t('dashboard.wordsDrawn') || '今日单词' }} ({{ day.words.length }})</h3>
              <div class="words-grid">
                <div v-for="word in day.words" :key="word.id" class="word-card-small">
                  <div class="word-text">
                    <span class="en">{{ word.english }}</span>
                    <span class="zh">{{ word.chinese }}</span>
                  </div>
                  <button class="icon-btn play-btn-sm" @click.stop="playSentenceAudio(word.english)">
                    <Volume2 :size="16" />
                  </button>
                </div>
              </div>
            </div>

            <!-- Daily Articles Section -->
            <div v-if="day.articles.length > 0" class="daily-articles-section">
              <h3 class="section-title-sm">{{ $t('common.articles') || '文章与对话' }} ({{ day.articles.length }})</h3>
              <div class="articles-grid">
                <div v-for="article in day.articles" :key="article.id" class="article-card" @click="openArticle(article.id)">
                  <div class="article-meta">
                    <span class="badge" :class="`Level-${article.difficultyLevel}`">{{ formatLevel(article.difficultyLevel) }}</span>
                    <span class="date">{{ formatTime(article.createdAt) }}</span>
                  </div>
                  <h3>{{ article.title }}</h3>
                  <p class="topic">{{ article.topic || 'General' }} • {{ article.genre }}</p>
                  <div class="card-footer">
                    <span class="mode-icon">
                      <FileText v-if="article.outputMode !== 'dialogue'" :size="16" />
                      <MessageSquare v-if="article.outputMode !== 'article'" :size="16" />
                    </span>
                    <span class="length-label">{{ lengthLabel(article.length) }}</span>
                    <ChevronRight :size="18" />
                  </div>
                </div>
              </div>
            </div>
          </div>
        </div>
      </div>
    </div>

    <!-- Generate View -->
    <div v-if="viewMode === 'generate'" class="generate-container fade-in">
      <header class="page-header">
        <button @click="viewMode = 'list'" class="back-btn">
          <ArrowLeft :size="20" />
          <span>{{ $t('common.back') }}</span>
        </button>
        <h1>{{ $t('study.generateTitle') }}</h1>
      </header>

      <div class="generate-card">
        <form @submit.prevent="handleGenerate">
          <div class="form-section">
            <h3>1. {{ $t('study.selection') }}</h3>
            <div class="form-group">
              <label>{{ $t('study.selectWords') }}</label>
              
              <div class="selection-controls">
                <div class="search-box">
                  <input 
                    type="text" 
                    v-model="wordSearchQuery" 
                    placeholder="搜索系统单词 (中文或英文)" 
                    @keyup.enter="handleWordSearch"
                    class="modal-input"
                  >
                  <button type="button" @click="handleWordSearch" class="btn secondary sm">搜索</button>
                  <button v-if="wordSearchQuery" type="button" @click="wordSearchQuery = ''" class="btn-link">清除搜索</button>
                </div>
                
                <div class="date-picker-box" v-if="!wordSearchQuery">
                  <span>按日期选择: </span>
                  <input type="date" v-model="genSelectedDate" class="modal-input sm">
                </div>
              </div>

              <div v-if="loadingWords || searching" class="loader-small"></div>
              <div v-else class="drawn-words-selector">
                <div v-if="displayedDrawnWords.length === 0" class="empty-hint">
                  {{ wordSearchQuery ? '未找到相关单词' : '该日期没有已抽取的单词' }}
                </div>
                <div 
                  v-for="word in displayedDrawnWords" 
                  :key="word.id" 
                  class="selectable-word"
                  :class="{ selected: selectedWordIds.includes(word.id) }"
                  @click="toggleWord(word.id)"
                >
                  <span class="en">{{ word.english }}</span>
                  <span class="zh">{{ word.chinese }}</span>
                </div>
              </div>
              <div class="selector-actions">
                <button type="button" @click="selectAllWords" class="btn-link">{{ $t('study.selectAll') }}</button>
                <button type="button" @click="selectedWordIds = []" class="btn-link">{{ $t('study.clear') }}</button>
                <span class="count">{{ selectedWordIds.length }} {{ $t('study.selected') }}</span>
              </div>
            </div>
          </div>

          <div class="form-section">
            <h3>2. {{ $t('study.configuration') }}</h3>
            <div class="form-grid">
              <div class="form-group">
                <label>{{ $t('library.difficulty') }}</label>
                <select v-model="genForm.difficultyLevel" class="modal-input">
                  <option :value="1">{{ $t('library.difficultyLevels.basic') }}</option>
                  <option :value="2">{{ $t('library.difficultyLevels.elementary') }}</option>
                  <option :value="3">{{ $t('library.difficultyLevels.intermediate') }}</option>
                  <option :value="4">{{ $t('library.difficultyLevels.advanced') }}</option>
                </select>
              </div>
              <div class="form-group">
                <label>{{ $t('library.genre') }}</label>
                <select v-model="genForm.genre" class="modal-input">
                  <option value="daily conversation">{{ $t('study.genres.conversation') }}</option>
                  <option value="campus life">{{ $t('study.genres.campus') }}</option>
                  <option value="business">{{ $t('study.genres.business') }}</option>
                  <option value="travel">{{ $t('study.genres.travel') }}</option>
                  <option value="story">{{ $t('study.genres.story') }}</option>
                  <option value="news">{{ $t('study.genres.news') }}</option>
                </select>
              </div>
              <div class="form-group">
                <label>{{ $t('library.topic') }}</label>
                <input type="text" v-model="genForm.topic" :placeholder="$t('library.topic')" class="modal-input">
              </div>
              <div class="form-group">
                <label>篇幅</label>
                <select v-model="genForm.length" class="modal-input">
                  <option value="short">短篇</option>
                  <option value="medium">中篇</option>
                  <option value="long">长篇</option>
                  <option value="extra_long">超长篇</option>
                </select>
              </div>
              <div class="form-group">
                <label>{{ $t('study.mode') }}</label>
                <select v-model="genForm.outputMode" class="modal-input">
                  <option value="both">{{ $t('study.both') }}</option>
                  <option value="article">{{ $t('study.onlyArticle') }}</option>
                  <option value="dialogue">{{ $t('study.onlyDialogue') }}</option>
                </select>
              </div>
            </div>
          </div>

          <button type="submit" :disabled="submitting || generationWordIds.length === 0" class="btn primary full-btn">
            <Sparkles v-if="!submitting" :size="20" />
            <span v-if="!submitting">{{ $t('study.generateBtn') }}</span>
            <span v-else class="loader"></span>
          </button>
        </form>
      </div>
    </div>

    <!-- Reader View -->
    <div v-if="viewMode === 'reader' && currentArticle" class="reader-container fade-in">
      <header class="reader-header">
        <div class="header-left">
          <button @click="viewMode = 'list'" class="icon-btn">
            <ArrowLeft :size="20" />
          </button>
          <h2>{{ currentArticle.title }}</h2>
        </div>
        <div class="header-right">
          <div class="preview-actions">
            <button @click="handleGenerate" :disabled="submitting || generationWordIds.length === 0" class="btn secondary sm">
              <Sparkles v-if="!submitting" :size="16" />
              <span>{{ submitting ? '生成中' : '重新生成' }}</span>
            </button>
            <button v-if="pendingArticlePreview" @click="saveArticlePreview" :disabled="submitting" class="btn primary sm">
              <span v-if="!submitting">满意，保存入库</span>
              <span v-else class="loader"></span>
            </button>
            <button @click="deleteCurrentArticle" :disabled="submitting" class="btn danger sm">
              <X :size="16" />
              <span>{{ pendingArticlePreview ? '删除预览' : '删除' }}</span>
            </button>
          </div>
          <div class="tab-switcher" v-if="currentArticle.outputMode === 'both'">
            <button 
              :class="{ active: activeTab === 'article' }" 
              @click="activeTab = 'article'"
            >{{ $t('study.article') }}</button>
            <button 
              :class="{ active: activeTab === 'dialogue' }" 
              @click="activeTab = 'dialogue'"
            >{{ $t('study.dialogue') }}</button>
          </div>
        </div>
      </header>

      <div v-if="articleChoices.length > 1" class="article-choice-tabs">
        <button
          v-for="(article, index) in articleChoices"
          :key="`${article.id}-${index}`"
          :class="{ active: currentArticle === article }"
          @click="selectArticleChoice(article)"
        >
          第 {{ index + 1 }} 篇
          <span>{{ article.words.length }} 词</span>
        </button>
      </div>

      <div class="reader-content">
        <!-- Main Content Area -->
        <div class="main-pane">
          <div class="pane-header">
            <span class="pane-title">{{ activeTab === 'article' ? $t('study.article') : $t('study.dialogue') }}</span>
            <button @click="playAudio" :disabled="playing" class="play-btn">
              <Volume2 v-if="!playing" :size="18" />
              <div v-else class="wave-icon"><span></span><span></span><span></span></div>
              <span>{{ playing ? $t('study.playing') : $t('study.listen') }}</span>
            </button>
          </div>

          <div class="content-body">
            <div v-if="activeTab === 'article'" class="article-text">
              <div v-for="(sentence, idx) in articleSentences" :key="idx" 
                   class="sentence" 
                   :class="{ active: selectedSentence?.sentence === sentence.sentence }"
                   @click="selectSentence(sentence)">
                <span
                  v-for="(part, partIdx) in highlightTextParts(sentence.sentence)"
                  :key="partIdx"
                  :class="{ 'term-highlight': part.highlight }"
                >{{ part.text }}</span>
              </div>
            </div>
            
            <div v-if="activeTab === 'dialogue'" class="dialogue-text">
              <div v-for="(line, idx) in dialogueLines" :key="idx" class="dialogue-line">
                <div class="sentence" 
                     :class="{ active: selectedSentence?.sentence === line.sentence }"
                     @click="selectSentence(line)">
                  <span
                    v-for="(part, partIdx) in highlightTextParts(line.sentence)"
                    :key="partIdx"
                    :class="{ 'term-highlight': part.highlight }"
                  >{{ part.text }}</span>
                </div>
              </div>
            </div>
          </div>

          <div class="translation-area" :class="{ show: showFullTranslation }">
            <button @click="showFullTranslation = !showFullTranslation" class="toggle-translation">
              {{ showFullTranslation ? $t('study.hideTranslation') : $t('study.showTranslation') }}
            </button>
            <p v-if="showFullTranslation" class="full-translation">
              {{ activeTab === 'article' ? currentArticle.article?.translation : currentArticle.dialogue?.translation }}
            </p>
          </div>
        </div>

        <!-- Sidebar / Analysis Area -->
        <div class="analysis-pane" :class="{ open: selectedSentence }">
          <div v-if="selectedSentence" class="analysis-card fade-in">
            <div class="analysis-header">
              <h3>{{ $t('study.sentenceAnalysis') }}</h3>
              <button @click="selectedSentence = null" class="close-btn"><X :size="18" /></button>
            </div>
            <div class="analysis-body">
              <div class="analysis-item">
                <label>English</label>
                <p class="en">{{ selectedSentence.sentence }}</p>
              </div>
              <div class="analysis-item">
                <label>{{ $t('study.showTranslation') }}</label>
                <p class="zh">{{ selectedSentence.translation }}</p>
              </div>
              <div class="analysis-item">
                <label>{{ $t('study.analysis') }}</label>
                <p class="pattern"><code>{{ selectedSentence.pattern }}</code></p>
              </div>
              <div class="analysis-item">
                <label>{{ $t('study.analysis') }}</label>
                <p class="explanation">{{ selectedSentence.analysis }}</p>
              </div>
              <button @click="playSentenceAudio(selectedSentence.sentence)" class="btn secondary sm">
                <Volume2 :size="16" />
                <span>{{ $t('study.hearSentence') }}</span>
              </button>
            </div>
          </div>
          <div v-else class="analysis-empty">
            <MousePointer2 :size="32" />
            <p>{{ $t('study.clickToAnalyze') }}</p>
          </div>

          <!-- Vocabulary List -->
          <div class="vocab-card">
            <h3>{{ $t('study.vocabInArticle') }}</h3>
            <div class="vocab-list">
              <div v-for="word in currentArticle.words" :key="word.id" class="vocab-item">
                <span class="en">{{ word.english }}</span>
                <span class="zh">{{ word.chinese }}</span>
              </div>
            </div>
          </div>
        </div>
      </div>
    </div>

    <!-- Audio Player (Hidden) -->
    <audio ref="audioPlayer" @ended="playing = false" @pause="playing = false" @error="playing = false"></audio>
  </div>
</template>

<script setup lang="ts">
import { ref, onMounted, reactive, computed, watch } from 'vue';
import { useI18n } from 'vue-i18n';
import api from '../api/client';
import { waitForGenerationJob } from '../composables/useGenerationJob';
import StudyCalendar from '../components/StudyCalendar.vue';
import type {
  ArticleDetail,
  ArticleSummary,
  DrawnWord,
  DrawnWordsResponse,
  GenerationJobAccepted,
  GenerateArticleResponse,
  GeneratedArticleItem,
  SentenceAnalysis,
  SpeechResponse,
  DailyStudyStats,
} from '../types/api';
import { 
  Plus, 
  BookOpen, 
  FileText, 
  MessageSquare, 
  ChevronRight, 
  ArrowLeft, 
  Sparkles,
  Volume2,
  X,
  MousePointer2,
  Info,
  CalendarIcon
} from 'lucide-vue-next';

const viewMode = ref<'list' | 'generate' | 'reader'>('list');
const activeTab = ref<'article' | 'dialogue'>('article');
const loading = ref(true);
const loadingWords = ref(false);
const submitting = ref(false);
const playing = ref(false);
const showFullTranslation = ref(false);

const articles = ref<ArticleSummary[]>([]);
const drawnWords = ref<DrawnWord[]>([]);
const generationWords = ref<DrawnWord[]>([]);
const selectedWordIds = ref<number[]>([]);
const currentArticle = ref<ArticleDetail | null>(null);
const articleChoices = ref<ArticleDetail[]>([]);
const selectedSentence = ref<SentenceAnalysis | null>(null);
const audioPlayer = ref<HTMLAudioElement | null>(null);
const pendingArticlePreview = computed(() => currentArticle.value?.id === 0);
const generationWordIds = computed(() => {
  if (selectedWordIds.value.length > 0) {
    return selectedWordIds.value;
  }

  return currentArticle.value?.words.map((word) => word.id) || [];
});

const dailyStats = ref<DailyStudyStats | null>(null);
const selectedDate = ref<string>(new Date().toISOString().split('T')[0]);
const showCalendar = ref(false);

const genSelectedDate = ref<string>(new Date().toISOString().split('T')[0]);
const wordSearchQuery = ref('');
const searchResults = ref<DrawnWord[]>([]);
const searching = ref(false);

const genForm = reactive({
  difficultyLevel: 2,
  genre: 'daily conversation',
  topic: '',
  length: 'short',
  outputMode: 'article'
});

const wordCounts = computed(() => {
  const counts: Record<string, number> = {};
  if (dailyStats.value) {
    dailyStats.value.days.forEach(day => {
      counts[day.day] = day.drawnWords;
    });
  }
  return counts;
});

const displayedDrawnWords = computed(() => {
  if (wordSearchQuery.value.trim()) {
    return searchResults.value;
  }

  return generationWords.value;
});

const handleWordSearch = async () => {
  if (!wordSearchQuery.value.trim()) {
    searchResults.value = [];
    return;
  }
  
  searching.value = true;
  try {
    const data = await api.get<DrawnWordsResponse>(`/api/words/search?q=${encodeURIComponent(wordSearchQuery.value)}&limit=50`);
    searchResults.value = data.words;
  } catch (err) {
    console.error('Search failed', err);
  } finally {
    searching.value = false;
  }
};

watch(wordSearchQuery, () => {
  if (!wordSearchQuery.value) {
    searchResults.value = [];
  }
});

watch(genSelectedDate, () => {
  if (viewMode.value === 'generate' && !wordSearchQuery.value.trim()) {
    fetchGenerationWords();
  }
});

watch(viewMode, (next) => {
  if (next === 'generate' && generationWords.value.length === 0) {
    fetchGenerationWords();
  }
});

const fetchDailyStats = async () => {
  try {
    const data = await api.get<DailyStudyStats>('/api/stats/daily?days=90');
    dailyStats.value = data;
    
    // Default to today. If today has no content, we'll handle it in the display logic.
  } catch (err) {
    console.error('Failed to fetch daily stats', err);
  }
};

const handleSelectDate = (date: string) => {
  selectedDate.value = date;
};

const filteredTimeline = computed(() => {
  const today = new Date().toISOString().split('T')[0];
  const targetDate = selectedDate.value;
  
  const dayContent = timelineDates.value.find(d => d.dateStr === targetDate);
  
  if (dayContent) {
    return [dayContent];
  }
  
  // If no content for selected date and it's today, find latest previous content
  if (targetDate === today) {
    const latest = timelineDates.value[0];
    if (latest) return [latest];
  }
  
  return [];
});

const hasContentForToday = computed(() => {
  const today = new Date().toISOString().split('T')[0];
  return timelineDates.value.some(d => d.dateStr === today);
});

const showNoContentHint = computed(() => {
  const today = new Date().toISOString().split('T')[0];
  return selectedDate.value === today && !hasContentForToday.value && timelineDates.value.length > 0;
});

const normalizeArticle = (data: ArticleDetail | GenerateArticleResponse): ArticleDetail => {
  if ('id' in data) {
    return data;
  }

  const { articleId, ...rest } = data;
  return {
    id: articleId,
    ...rest,
  };
};

const normalizeArticleItem = (item: GeneratedArticleItem): ArticleDetail => ({
  id: item.articleId,
  title: item.title,
  outputMode: item.outputMode,
  topic: item.topic,
  genre: item.genre,
  level: item.level,
  difficultyLevel: item.difficultyLevel,
  length: item.length,
  article: item.article,
  dialogue: item.dialogue,
  openAiResponseId: item.openAiResponseId,
  words: item.words,
  createdAt: item.createdAt,
});

const applyGeneratedArticleResponse = (data: GenerateArticleResponse) => {
  const choices = data.items?.length
    ? data.items.map(normalizeArticleItem)
    : [normalizeArticle(data)];
  articleChoices.value = choices;
  currentArticle.value = choices[0] || normalizeArticle(data);
  activeTab.value = currentArticle.value.outputMode === 'dialogue' ? 'dialogue' : 'article';
  selectedSentence.value = null;
  showFullTranslation.value = false;
};

const fetchArticles = async () => {
  loading.value = true;
  try {
    const data = await api.get<ArticleSummary[]>('/api/articles');
    articles.value = data;
  } catch (err) {
    console.error(err);
  } finally {
    loading.value = false;
  }
};

const fetchDrawnWords = async () => {
  loadingWords.value = true;
  try {
    const data = await api.get<DrawnWordsResponse>('/api/words/drawn?limit=100');
    drawnWords.value = data.words;
  } catch (err) {
    console.error(err);
  } finally {
    loadingWords.value = false;
  }
};

const fetchGenerationWords = async () => {
  loadingWords.value = true;
  try {
    const timezoneOffsetMinutes = -new Date().getTimezoneOffset();
    const data = await api.get<DrawnWordsResponse>(
      `/api/words/drawn?day=${encodeURIComponent(genSelectedDate.value)}&timezoneOffsetMinutes=${timezoneOffsetMinutes}&limit=100`,
    );
    generationWords.value = data.words;
  } catch (err) {
    console.error(err);
  } finally {
    loadingWords.value = false;
  }
};

const toggleWord = (id: number) => {
  const idx = selectedWordIds.value.indexOf(id);
  if (idx > -1) {
    selectedWordIds.value.splice(idx, 1);
  } else if (selectedWordIds.value.length < 100) {
    selectedWordIds.value.push(id);
  } else {
    alert('Max 100 words allowed');
  }
};

const selectAllWords = () => {
  selectedWordIds.value = displayedDrawnWords.value.slice(0, 100).map((word) => word.id);
};

const handleGenerate = async () => {
  const wordIds = generationWordIds.value;
  if (wordIds.length === 0) {
    alert('请先选择单词');
    return;
  }

  submitting.value = true;
  try {
    const payload = {
      ...genForm,
      wordIds
    };
    const accepted = await api.post<GenerationJobAccepted>('/api/generation-jobs/article-preview', payload);
    const data = await waitForGenerationJob<GenerateArticleResponse>(accepted);
    applyGeneratedArticleResponse(data);
    viewMode.value = 'reader';
  } catch (err) {
    alert(err);
  } finally {
    submitting.value = false;
  }
};

const openArticle = async (id: number) => {
  loading.value = true;
  try {
    const data = await api.get<ArticleDetail>(`/api/articles/${id}`);
    currentArticle.value = normalizeArticle(data);
    articleChoices.value = [currentArticle.value];
    syncGenerationStateFromArticle(currentArticle.value);
    viewMode.value = 'reader';
    activeTab.value = data.outputMode === 'dialogue' ? 'dialogue' : 'article';
    selectedSentence.value = null;
    showFullTranslation.value = false;
  } catch (err) {
    alert(err);
  } finally {
    loading.value = false;
  }
};

const selectSentence = (sentence: SentenceAnalysis) => {
  selectedSentence.value = sentence;
};

const selectArticleChoice = (article: ArticleDetail) => {
  currentArticle.value = article;
  syncGenerationStateFromArticle(article);
  activeTab.value = article.outputMode === 'dialogue' ? 'dialogue' : 'article';
  selectedSentence.value = null;
  showFullTranslation.value = false;
};

const syncGenerationStateFromArticle = (article: ArticleDetail) => {
  selectedWordIds.value = article.words.map((word) => word.id).slice(0, 100);
  genForm.difficultyLevel = article.difficultyLevel || genForm.difficultyLevel;
  genForm.genre = article.genre || genForm.genre;
  genForm.topic = article.topic || '';
  genForm.length = article.length || genForm.length;
  genForm.outputMode = article.outputMode || genForm.outputMode;
};

const deleteCurrentArticle = async () => {
  if (!currentArticle.value) return;

  const article = currentArticle.value;
  submitting.value = true;
  try {
    if (!pendingArticlePreview.value) {
      await api.delete(`/api/articles/${article.id}`);
      articles.value = articles.value.filter((item) => item.id !== article.id);
      fetchDailyStats();
    }

    articleChoices.value = pendingArticlePreview.value
      ? articleChoices.value.filter((item) => item !== article)
      : articleChoices.value.filter((item) => item.id !== article.id);
    currentArticle.value = articleChoices.value[0] || null;
    if (currentArticle.value) {
      syncGenerationStateFromArticle(currentArticle.value);
      activeTab.value = currentArticle.value.outputMode === 'dialogue' ? 'dialogue' : 'article';
    } else {
      viewMode.value = 'generate';
    }
    selectedSentence.value = null;
    showFullTranslation.value = false;
  } catch (err: any) {
    alert(err.message || err);
  } finally {
    submitting.value = false;
  }
};

const getAudioUrl = (url: string) => {
  if (url.startsWith('http')) {
    return url;
  }

  return `${import.meta.env.VITE_API_BASE_URL || ''}${url}`;
};

const getActiveReadingText = () => {
  if (!currentArticle.value) {
    return '';
  }

  const block = activeTab.value === 'article'
    ? currentArticle.value.article
    : currentArticle.value.dialogue;

  return block?.content?.trim() || '';
};

const isAsciiLetterOrDigit = (value: string) => /[A-Za-z0-9]/.test(value);

const canUseMatch = (text: string, start: number, length: number) => {
  const before = start > 0 ? text[start - 1] : '';
  const after = start + length < text.length ? text[start + length] : '';
  return (!before || !isAsciiLetterOrDigit(before)) && (!after || !isAsciiLetterOrDigit(after));
};

const highlightTextParts = (text: string) => {
  const terms = (currentArticle.value?.words || [])
    .map((word) => word.english.trim())
    .filter(Boolean)
    .sort((a, b) => b.length - a.length);

  if (!terms.length || !text) {
    return [{ text, highlight: false }];
  }

  const parts: Array<{ text: string; highlight: boolean }> = [];
  const lowerText = text.toLowerCase();
  const lowerTerms = terms.map((term) => ({ raw: term, lower: term.toLowerCase() }));
  let cursor = 0;

  while (cursor < text.length) {
    let matched = '';
    for (const term of lowerTerms) {
      if (
        lowerText.startsWith(term.lower, cursor) &&
        canUseMatch(text, cursor, term.raw.length)
      ) {
        matched = text.slice(cursor, cursor + term.raw.length);
        break;
      }
    }

    if (matched) {
      parts.push({ text: matched, highlight: true });
      cursor += matched.length;
      continue;
    }

    const last = parts[parts.length - 1];
    const nextChar = text[cursor];
    if (last && !last.highlight) {
      last.text += nextChar;
    } else {
      parts.push({ text: nextChar, highlight: false });
    }
    cursor += 1;
  }

  return parts;
};

const playAudio = async () => {
  if (playing.value || !currentArticle.value) return;

  playing.value = true;
  try {
    const sourceKind = activeTab.value === 'article' ? 'content' : 'dialogue';
    const payload = pendingArticlePreview.value
      ? {
          text: getActiveReadingText(),
          sourceKind,
        }
      : {
          articleId: currentArticle.value.id,
          sourceKind,
        };
    const data = await api.post<SpeechResponse>('/api/audio/speech', payload);
    if (audioPlayer.value) {
      audioPlayer.value.src = getAudioUrl(data.url);
      await audioPlayer.value.play();
    }
  } catch (err) {
    alert('语音生成或播放失败');
    playing.value = false;
  }
};

const playSentenceAudio = async (text: string) => {
  try {
    const payload = { text };
    const data = await api.post<SpeechResponse>('/api/audio/speech', payload);
    const audio = new Audio(getAudioUrl(data.url));
    await audio.play();
  } catch (err) {
    console.error(err);
  }
};

const normalizeSentenceKey = (value: string) => value.trim().replace(/\s+/g, ' ').toLowerCase();

const splitArticleText = (text: string) => {
  return (text.match(/[^.!?\n]+[.!?]+["']?|[^.!?\n]+/g) || [text])
    .map((item) => item.trim())
    .filter(Boolean);
};

const buildReadableSentences = (content: string, analyses: SentenceAnalysis[], dialogue: boolean) => {
  const analysisBySentence = new Map(
    analyses.map((item) => [normalizeSentenceKey(item.sentence), item]),
  );
  const chunks = dialogue
    ? content.split(/\r?\n/).map((line) => line.trim()).filter(Boolean)
    : splitArticleText(content);

  return chunks.map((sentence) => {
    const key = normalizeSentenceKey(sentence);
    const exact = analysisBySentence.get(key);
    const fuzzy = exact || analyses.find((item) => {
      const itemKey = normalizeSentenceKey(item.sentence);
      return key.includes(itemKey) || itemKey.includes(key);
    });

    return fuzzy
      ? { ...fuzzy, sentence }
      : { sentence, translation: '', pattern: '', analysis: '' };
  });
};

const articleSentences = computed(() => {
  const block = currentArticle.value?.article;
  return block ? buildReadableSentences(block.content, block.sentenceAnalyses || [], false) : [];
});

const dialogueLines = computed(() => {
  const block = currentArticle.value?.dialogue;
  return block ? buildReadableSentences(block.content, block.sentenceAnalyses || [], true) : [];
});

const { t } = useI18n();

const formatLevel = (level: number) => {
  const levels = [
    '', 
    t('library.difficultyLevels.basic'), 
    t('library.difficultyLevels.elementary'), 
    t('library.difficultyLevels.intermediate'), 
    t('library.difficultyLevels.advanced')
  ];
  return levels[level] || 'Unknown';
};

const formatTime = (dateStr: string) => {
  return new Date(dateStr).toLocaleTimeString([], {hour: '2-digit', minute:'2-digit'});
};

const lengthLabel = (length: string) => ({
  short: '短篇',
  medium: '中篇',
  long: '长篇',
  extra_long: '超长篇',
}[length] || length);

const saveArticlePreview = async () => {
  if (!currentArticle.value || !pendingArticlePreview.value) return;

  submitting.value = true;
  try {
    const payload = {
      title: currentArticle.value.title,
      outputMode: currentArticle.value.outputMode,
      topic: currentArticle.value.topic,
      genre: currentArticle.value.genre,
      level: currentArticle.value.level,
      difficultyLevel: currentArticle.value.difficultyLevel,
      length: currentArticle.value.length,
      article: currentArticle.value.article,
      dialogue: currentArticle.value.dialogue,
      words: currentArticle.value.words,
      openAiResponseId: currentArticle.value.openAiResponseId
    };
    const data = await api.post<GenerateArticleResponse>('/api/articles/save', payload);
    applyGeneratedArticleResponse(data);
    fetchArticles();
    fetchDailyStats();
  } catch (err) {
    alert(err);
  } finally {
    submitting.value = false;
  }
};

const timelineDates = computed(() => {
  const map = new Map<string, { words: DrawnWord[], articles: ArticleSummary[] }>();
  
  const addDate = (dateStr: string) => {
    const date = new Date(dateStr);
    const dStr = `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}`;
    if (!map.has(dStr)) map.set(dStr, { words: [], articles: [] });
    return dStr;
  };

  drawnWords.value.forEach(w => {
    if (w.drawnAt) {
      const d = addDate(w.drawnAt);
      map.get(d)!.words.push(w);
    }
  });

  articles.value.forEach(a => {
    const d = addDate(a.createdAt);
    map.get(d)!.articles.push(a);
  });

  const sortedDates = Array.from(map.keys()).sort((a, b) => new Date(b).getTime() - new Date(a).getTime());
  const todayStr = new Date().toISOString().split('T')[0];
  
  return sortedDates.map(dateStr => {
    const date = new Date(dateStr);
    return {
      dateStr,
      dateDisplay: date.toLocaleDateString(),
      isToday: dateStr === todayStr,
      words: map.get(dateStr)!.words,
      articles: map.get(dateStr)!.articles
    };
  });
});

onMounted(() => {
  fetchArticles();
  fetchDrawnWords();
  fetchDailyStats();
});
</script>

<style scoped>
.study-page {
  display: flex;
  flex-direction: column;
  min-height: calc(100vh - 150px);
}

.page-header {
  display: flex;
  justify-content: space-between;
  align-items: center;
  margin-bottom: var(--spacing-xl);
}

.header-actions {
  display: flex;
  gap: var(--spacing-md);
  align-items: center;
}

.calendar-overlay {
  position: fixed;
  top: 0;
  left: 0;
  right: 0;
  bottom: 0;
  background: rgba(0, 0, 0, 0.2);
  backdrop-filter: blur(2px);
  z-index: 1000;
  display: flex;
  justify-content: center;
  align-items: flex-start;
  padding-top: 80px; /* Space from top */
}

.calendar-modal {
  width: fit-content;
  z-index: 1001;
}

:deep(.calendar-widget) {
  box-shadow: var(--shadow-xl);
  border: 1px solid var(--border);
  border-radius: var(--radius-lg);
}

@media (max-width: 767px) {
  .calendar-overlay {
    padding-top: 60px;
  }
}

.info-banner {
  background: var(--primary-light);
  color: var(--primary);
  padding: var(--spacing-md) var(--spacing-lg);
  border-radius: var(--radius-lg);
  display: flex;
  gap: var(--spacing-md);
  align-items: flex-start;
  margin-bottom: var(--spacing-xl);
  border: 1px solid var(--primary);
}

.banner-content {
  display: flex;
  flex-direction: column;
  gap: 4px;
}

.banner-content p {
  margin: 0;
  font-size: 0.95rem;
}

.banner-content .btn-link {
  text-align: left;
  font-weight: 700;
  font-size: 0.9rem;
}

.back-btn {
  display: flex;
  align-items: center;
  gap: 8px;
  background: transparent;
  color: var(--text-muted);
  font-weight: 600;
}

.articles-grid {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(280px, 1fr));
  gap: var(--spacing-lg);
}

.article-card {
  background: var(--bg-card);
  padding: var(--spacing-lg);
  border-radius: var(--radius-lg);
  border: 1px solid var(--border);
  cursor: pointer;
  transition: all 0.2s;
  display: flex;
  flex-direction: column;
  gap: var(--spacing-sm);
}

.article-card:hover {
  border-color: var(--primary);
  transform: translateY(-2px);
  box-shadow: var(--shadow-md);
}

.article-meta {
  display: flex;
  justify-content: space-between;
  align-items: center;
}

.badge {
  padding: 4px 8px;
  border-radius: var(--radius-sm);
  font-size: 0.7rem;
  font-weight: 700;
  text-transform: uppercase;
  background: var(--bg-app);
}

.badge.Level-1 { color: #16a34a; background: #f0fdf4; }
.badge.Level-2 { color: #0ea5e9; background: #f0f9ff; }
.badge.Level-3 { color: #f97316; background: #fff7ed; }
.badge.Level-4 { color: #db2777; background: #fdf2f8; }

.date {
  font-size: 0.75rem;
  color: var(--text-light);
}

.article-card h3 {
  font-size: 1.1rem;
  font-weight: 700;
  line-height: 1.4;
  margin: 4px 0;
}

.topic {
  font-size: 0.85rem;
  color: var(--text-muted);
}

.card-footer {
  margin-top: auto;
  padding-top: var(--spacing-sm);
  display: flex;
  justify-content: space-between;
  align-items: center;
  color: var(--text-light);
}

.mode-icon {
  display: flex;
  gap: 4px;
}

.length-label {
  margin-left: auto;
  font-size: 0.75rem;
  font-weight: 700;
  color: var(--primary);
  background: var(--primary-light);
  padding: 3px 8px;
  border-radius: var(--radius-full);
}

.empty-state {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  padding: 100px 0;
  gap: var(--spacing-md);
  color: var(--text-muted);
}

/* Generate View Styles */
.generate-card {
  background: var(--bg-card);
  padding: var(--spacing-xl);
  border-radius: var(--radius-lg);
  box-shadow: var(--shadow-sm);
  border: 1px solid var(--border);
}

.form-section {
  margin-bottom: var(--spacing-xl);
}

.form-section h3 {
  font-size: 1rem;
  margin-bottom: var(--spacing-md);
  color: var(--text-main);
  border-bottom: 1px solid var(--border);
  padding-bottom: 8px;
}

.selection-controls {
  display: flex;
  flex-direction: column;
  gap: var(--spacing-md);
  margin-bottom: var(--spacing-md);
}

.search-box {
  display: flex;
  gap: var(--spacing-sm);
  align-items: center;
}

.search-box .modal-input {
  flex: 1;
}

.date-picker-box {
  display: flex;
  align-items: center;
  gap: var(--spacing-sm);
  font-size: 0.9rem;
  color: var(--text-muted);
}

.modal-input.sm {
  padding: 8px;
  font-size: 0.85rem;
}

.empty-hint {
  width: 100%;
  padding: var(--spacing-xl);
  text-align: center;
  color: var(--text-light);
  font-style: italic;
}

.drawn-words-selector {
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
  max-height: 250px;
  overflow-y: auto;
  padding: 8px;
  background: var(--bg-app);
  border-radius: var(--radius-md);
  border: 1px solid var(--border);
}

.selectable-word {
  padding: 6px 12px;
  background: white;
  border-radius: var(--radius-full);
  border: 1px solid var(--border);
  cursor: pointer;
  display: flex;
  gap: 8px;
  font-size: 0.85rem;
  transition: all 0.2s;
}

.selectable-word:hover {
  border-color: var(--primary-light);
}

.selectable-word.selected {
  background: var(--primary);
  color: white;
  border-color: var(--primary);
}

.selectable-word .zh {
  opacity: 0.7;
  font-size: 0.75rem;
}

.selector-actions {
  display: flex;
  gap: var(--spacing-md);
  align-items: center;
  margin-top: 8px;
  font-size: 0.85rem;
}

.btn-link {
  background: transparent;
  color: var(--primary);
  font-weight: 600;
  padding: 0;
}

.selector-actions .count {
  margin-left: auto;
  color: var(--text-muted);
}

.form-grid {
  display: grid;
  grid-template-columns: 1fr 1fr;
  gap: var(--spacing-lg);
}

@media (max-width: 600px) {
  .form-grid { grid-template-columns: 1fr; }
}

.form-group {
  display: flex;
  flex-direction: column;
  gap: 8px;
}

.form-group label {
  font-size: 0.9rem;
  font-weight: 600;
}

.modal-input {
  padding: 12px;
  border-radius: var(--radius-md);
  background: var(--bg-input);
  border: 1px solid transparent;
}

.full-btn {
  width: 100%;
  padding: 16px;
  margin-top: var(--spacing-lg);
  font-size: 1.1rem;
}

/* Reader Styles */
.reader-container {
  display: flex;
  flex-direction: column;
  height: 100%;
  gap: var(--spacing-md);
}

.reader-header {
  display: flex;
  justify-content: space-between;
  align-items: center;
  padding-bottom: var(--spacing-md);
  border-bottom: 1px solid var(--border);
}

.header-left {
  display: flex;
  align-items: center;
  gap: var(--spacing-md);
}

.preview-actions {
  display: flex;
  align-items: center;
  gap: var(--spacing-sm);
}

.preview-actions .btn.sm {
  padding: 8px 12px;
  font-size: 0.85rem;
}

.btn.danger {
  background: #fee2e2;
  color: #991b1b;
}

.icon-btn {
  background: var(--bg-app);
  width: 36px;
  height: 36px;
  border-radius: 50%;
  display: grid;
  place-items: center;
}

.tab-switcher {
  display: flex;
  background: var(--bg-app);
  padding: 4px;
  border-radius: var(--radius-md);
}

.tab-switcher button {
  padding: 6px 16px;
  border-radius: var(--radius-sm);
  font-size: 0.85rem;
  font-weight: 600;
  background: transparent;
  color: var(--text-muted);
}

.tab-switcher button.active {
  background: white;
  color: var(--primary);
  box-shadow: var(--shadow-sm);
}

.article-choice-tabs {
  display: flex;
  flex-wrap: wrap;
  gap: var(--spacing-sm);
}

.article-choice-tabs button {
  display: inline-flex;
  align-items: center;
  gap: 8px;
  padding: 8px 12px;
  border: 1px solid var(--border);
  border-radius: var(--radius-md);
  background: var(--bg-card);
  color: var(--text-main);
  font-weight: 700;
}

.article-choice-tabs button span {
  color: var(--text-muted);
  font-size: 0.75rem;
  font-weight: 600;
}

.article-choice-tabs button.active {
  border-color: var(--primary);
  background: var(--primary-light);
  color: var(--primary);
}

.reader-content {
  display: grid;
  grid-template-columns: 1fr 340px;
  gap: var(--spacing-lg);
  height: 100%;
}

@media (max-width: 1024px) {
  .reader-content {
    grid-template-columns: 1fr;
  }
}

.main-pane {
  background: var(--bg-card);
  border-radius: var(--radius-lg);
  border: 1px solid var(--border);
  display: flex;
  flex-direction: column;
  overflow: hidden;
}

.pane-header {
  padding: var(--spacing-md) var(--spacing-lg);
  border-bottom: 1px solid var(--border);
  display: flex;
  justify-content: space-between;
  align-items: center;
  background: #fafafa;
}

.pane-title {
  font-weight: 700;
  color: var(--text-main);
  text-transform: uppercase;
  font-size: 0.75rem;
  letter-spacing: 1px;
}

.play-btn {
  display: flex;
  align-items: center;
  gap: 8px;
  background: var(--primary);
  color: white;
  padding: 6px 14px;
  border-radius: var(--radius-full);
  font-size: 0.85rem;
  font-weight: 600;
}

.content-body {
  padding: var(--spacing-xl);
  flex: 1;
  font-size: 1.2rem;
  line-height: 1.8;
  color: var(--text-main);
  overflow-y: auto;
  max-height: 600px;
}

.sentence {
  display: inline;
  cursor: pointer;
  padding: 2px 4px;
  border-radius: 4px;
  transition: background 0.2s;
}

.sentence:hover {
  background: var(--primary-light);
}

.sentence.active {
  background: var(--primary-light);
  color: var(--primary);
  font-weight: 500;
}

.term-highlight {
  display: inline;
  padding: 1px 3px;
  border-radius: 4px;
  background: #fef08a;
  color: #713f12;
  font-weight: 800;
}

.dialogue-text {
  display: flex;
  flex-direction: column;
  gap: var(--spacing-md);
}

.dialogue-line {
  margin-bottom: var(--spacing-sm);
}

.translation-area {
  padding: var(--spacing-lg);
  border-top: 1px solid var(--border);
  background: var(--bg-app);
}

.toggle-translation {
  background: transparent;
  color: var(--primary);
  font-size: 0.85rem;
  font-weight: 600;
}

.full-translation {
  margin-top: var(--spacing-md);
  font-size: 1rem;
  color: var(--text-muted);
  line-height: 1.6;
}

/* Analysis Pane */
.analysis-pane {
  display: flex;
  flex-direction: column;
  gap: var(--spacing-lg);
}

.analysis-card {
  background: white;
  border-radius: var(--radius-lg);
  border: 1px solid var(--primary-light);
  box-shadow: var(--shadow-md);
  overflow: hidden;
}

.analysis-header {
  padding: var(--spacing-md);
  background: var(--primary-light);
  color: var(--primary);
  display: flex;
  justify-content: space-between;
  align-items: center;
}

.analysis-header h3 { font-size: 0.9rem; font-weight: 700; }

.analysis-body {
  padding: var(--spacing-lg);
  display: flex;
  flex-direction: column;
  gap: var(--spacing-md);
}

.analysis-item label {
  font-size: 0.7rem;
  text-transform: uppercase;
  color: var(--text-light);
  font-weight: 700;
  display: block;
  margin-bottom: 4px;
}

.analysis-item p {
  font-size: 0.95rem;
  line-height: 1.5;
}

.analysis-item .en { font-weight: 600; color: var(--primary); }
.analysis-item .pattern code { background: #f1f5f9; color: #475569; padding: 2px 6px; }

.analysis-empty {
  background: var(--bg-card);
  border-radius: var(--radius-lg);
  border: 1px dashed var(--border);
  padding: var(--spacing-xl);
  text-align: center;
  color: var(--text-light);
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: var(--spacing-md);
}

.vocab-card {
  background: var(--bg-card);
  padding: var(--spacing-lg);
  border-radius: var(--radius-lg);
  border: 1px solid var(--border);
}

.vocab-card h3 {
  font-size: 0.9rem;
  margin-bottom: var(--spacing-md);
  color: var(--text-muted);
}

.vocab-list {
  display: flex;
  flex-direction: column;
  gap: 8px;
}

.vocab-item {
  display: flex;
  justify-content: space-between;
  font-size: 0.9rem;
  padding-bottom: 4px;
  border-bottom: 1px solid var(--bg-app);
}

.vocab-item .en { font-weight: 600; }
.vocab-item .zh { color: var(--text-muted); }

/* Animation / Audio Icons */
.wave-icon {
  display: flex;
  align-items: flex-end;
  gap: 2px;
  height: 12px;
}
.wave-icon span {
  width: 2px;
  background: white;
  border-radius: 1px;
  animation: wave 0.8s ease-in-out infinite;
}
.wave-icon span:nth-child(2) { animation-delay: 0.1s; height: 100%; }
.wave-icon span:nth-child(1) { animation-delay: 0.2s; height: 60%; }
.wave-icon span:nth-child(3) { animation-delay: 0.3s; height: 80%; }

@keyframes wave {
  0%, 100% { height: 40%; }
  50% { height: 100%; }
}

.loader-small {
  width: 20px;
  height: 20px;
  border: 2px solid var(--primary-light);
  border-bottom-color: var(--primary);
  border-radius: 50%;
  animation: rotation 1s linear infinite;
}

.timeline-container {
  display: flex;
  flex-direction: column;
  gap: var(--spacing-xl);
  padding-left: var(--spacing-sm);
  border-left: 2px solid var(--border);
  margin-left: var(--spacing-md);
}

.timeline-day {
  position: relative;
}

.timeline-header {
  position: relative;
  margin-bottom: var(--spacing-lg);
  display: flex;
  align-items: center;
}

.timeline-dot {
  position: absolute;
  left: calc(var(--spacing-sm) * -1 - 9px); /* Center on border */
  width: 16px;
  height: 16px;
  background: var(--primary);
  border: 4px solid var(--bg-app);
  border-radius: 50%;
}

.timeline-date {
  font-size: 1.3rem;
  font-weight: 700;
  color: var(--text-main);
  display: flex;
  align-items: center;
  gap: var(--spacing-sm);
}

.timeline-content {
  padding-left: var(--spacing-lg);
  display: flex;
  flex-direction: column;
  gap: var(--spacing-xl);
}

.section-title-sm {
  font-size: 1rem;
  font-weight: 600;
  margin-bottom: var(--spacing-md);
  color: var(--text-muted);
}

.daily-words-section {
  margin-bottom: 0;
}

.words-grid {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(200px, 1fr));
  gap: var(--spacing-md);
}

.word-card-small {
  background: white;
  border: 1px solid var(--border);
  border-radius: var(--radius-md);
  padding: 12px;
  display: flex;
  justify-content: space-between;
  align-items: center;
  transition: all 0.2s;
}

.word-card-small:hover {
  border-color: var(--primary-light);
  box-shadow: var(--shadow-sm);
}

.word-text {
  display: flex;
  flex-direction: column;
  gap: 4px;
}

.word-text .en {
  font-weight: 600;
  color: var(--text-main);
}

.word-text .zh {
  font-size: 0.8rem;
  color: var(--text-muted);
}

.play-btn-sm {
  width: 32px;
  height: 32px;
  background: var(--bg-app);
  color: var(--primary);
  border: none;
  cursor: pointer;
  border-radius: 50%;
  display: flex;
  align-items: center;
  justify-content: center;
}

.play-btn-sm:hover {
  background: var(--primary-light);
}
@media (max-width: 767px) {
  .study-page { min-height: auto; }
  .page-header {
    margin-bottom: 14px;
    gap: 8px;
    flex-wrap: wrap;
  }
  .page-header h1 { font-size: 1.25rem; line-height: 1.25; }
  .page-header p { font-size: 0.82rem; }
  .back-btn { font-size: 0.85rem; }

  .articles-grid {
    grid-template-columns: 1fr;
    gap: 10px;
  }
  .article-card {
    padding: 12px;
    gap: 6px;
    border-radius: 12px;
  }
  .article-card h3 { font-size: 0.98rem; line-height: 1.35; }
  .topic { font-size: 0.78rem; }
  .badge { font-size: 0.65rem; padding: 3px 6px; }
  .date { font-size: 0.7rem; }
  .length-label { font-size: 0.68rem; padding: 2px 6px; }

  .empty-state { padding: 48px 0; }
  .empty-state svg { width: 36px; height: 36px; }

  .generate-card {
    padding: 14px;
    border-radius: 14px;
  }
  .form-section { margin-bottom: 16px; }
  .form-section h3 { font-size: 0.92rem; }
  .form-grid { grid-template-columns: 1fr; gap: 12px; }
  .form-group label { font-size: 0.82rem; }
  .modal-input { padding: 10px; }
  .full-btn { padding: 12px; font-size: 1rem; margin-top: 12px; }
  .selectable-word { padding: 5px 10px; font-size: 0.8rem; }
  .drawn-words-selector { max-height: 200px; padding: 6px; gap: 6px; }
  .selector-actions { font-size: 0.78rem; gap: 10px; }

  /* Reader / Article view */
  .reader-header { flex-wrap: wrap; gap: 8px; }
  .header-left { gap: 8px; }
  .reader-content { gap: 12px; }
  .pane-header { padding: 10px 12px; }
  .pane-title { font-size: 0.7rem; }
  .play-btn { padding: 5px 10px; font-size: 0.78rem; }
  .content-body {
    padding: 14px;
    font-size: 1rem;
    line-height: 1.7;
    max-height: none;
  }
  .translation-area { padding: 12px; }
  .full-translation { font-size: 0.92rem; margin-top: 8px; }

  .analysis-pane { gap: 12px; }
  .analysis-card { border-radius: 12px; }
  .analysis-header { padding: 10px 12px; }
  .analysis-header h3 { font-size: 0.85rem; }
  .analysis-body { padding: 12px; gap: 10px; }
  .analysis-item label { font-size: 0.65rem; }
  .analysis-item p { font-size: 0.88rem; }
  .vocab-card { padding: 12px; border-radius: 12px; }
  .vocab-card h3 { font-size: 0.82rem; margin-bottom: 8px; }
  .vocab-item { font-size: 0.85rem; }

  /* Timeline */
  .timeline-container {
    gap: 18px;
    padding-left: 6px;
    margin-left: 8px;
  }
  .timeline-header { margin-bottom: 10px; }
  .timeline-date { font-size: 1.05rem; }
  .timeline-dot { width: 12px; height: 12px; border-width: 3px; left: -13px; }
  .timeline-content {
    padding-left: 10px;
    gap: 14px;
  }
  .section-title-sm { font-size: 0.85rem; margin-bottom: 8px; }
  .words-grid {
    grid-template-columns: repeat(auto-fill, minmax(140px, 1fr));
    gap: 8px;
  }
  .word-card-small { padding: 8px 10px; }
  .word-text .en { font-size: 0.9rem; }
  .word-text .zh { font-size: 0.72rem; }
  .play-btn-sm { width: 28px; height: 28px; }
  .play-btn-sm svg { width: 14px; height: 14px; }

  .tab-switcher { padding: 3px; }
  .tab-switcher button { padding: 5px 12px; font-size: 0.78rem; }
  .icon-btn { width: 32px; height: 32px; }
  .icon-btn svg { width: 14px; height: 14px; }
}

@media (max-width: 380px) {
  .words-grid { grid-template-columns: 1fr; }
}
</style>
