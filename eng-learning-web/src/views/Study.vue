<template>
  <div class="study-page">
    <!-- List View -->
    <div v-if="viewMode === 'list'" class="list-container fade-in">
      <header class="page-header">
        <div>
          <h1>{{ $t('study.title') }}</h1>
          <p>{{ $t('study.subtitle') }}</p>
        </div>
        <button @click="viewMode = 'generate'" class="btn primary">
          <Plus :size="18" />
          <span>{{ $t('study.generateBtn') }}</span>
        </button>
      </header>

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
        <div v-for="day in timelineDates" :key="day.date" class="timeline-day fade-in">
          <div class="timeline-header">
            <div class="timeline-dot"></div>
            <h2 class="timeline-date">
              <span class="day-text">{{ day.isToday ? '今天' : day.date }}</span>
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
              <label>{{ $t('study.selectWords') }} (Max 50)</label>
              <div v-if="loadingWords" class="loader-small"></div>
              <div v-else class="drawn-words-selector">
                <div 
                  v-for="word in drawnWords" 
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

          <button type="submit" :disabled="submitting || selectedWordIds.length === 0" class="btn primary full-btn">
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
          <div v-if="pendingArticlePreview" class="preview-actions">
            <button @click="handleGenerate" :disabled="submitting" class="btn secondary sm">
              <Sparkles v-if="!submitting" :size="16" />
              <span>{{ submitting ? '生成中' : '重新生成' }}</span>
            </button>
            <button @click="saveArticlePreview" :disabled="submitting" class="btn primary sm">
              <span v-if="!submitting">满意，保存入库</span>
              <span v-else class="loader"></span>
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
                {{ sentence.sentence }}
              </div>
            </div>
            
            <div v-if="activeTab === 'dialogue'" class="dialogue-text">
              <div v-for="(line, idx) in dialogueLines" :key="idx" class="dialogue-line">
                <div class="sentence" 
                     :class="{ active: selectedSentence?.sentence === line.sentence }"
                     @click="selectSentence(line)">
                  {{ line.sentence }}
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
    <audio ref="audioPlayer" @ended="playing = false"></audio>
  </div>
</template>

<script setup lang="ts">
import { ref, onMounted, reactive, computed } from 'vue';
import { useI18n } from 'vue-i18n';
import api from '../api/client';
import { waitForGenerationJob } from '../composables/useGenerationJob';
import type {
  ArticleDetail,
  ArticleSummary,
  DrawnWord,
  DrawnWordsResponse,
  GenerationJobAccepted,
  GenerateArticleResponse,
  SentenceAnalysis,
  SpeechResponse,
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
  MousePointer2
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
const selectedWordIds = ref<number[]>([]);
const currentArticle = ref<ArticleDetail | null>(null);
const selectedSentence = ref<SentenceAnalysis | null>(null);
const audioPlayer = ref<HTMLAudioElement | null>(null);
const pendingArticlePreview = computed(() => currentArticle.value?.id === 0);

const genForm = reactive({
  difficultyLevel: 2,
  genre: 'daily conversation',
  topic: '',
  length: 'short',
  outputMode: 'article'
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

const toggleWord = (id: number) => {
  const idx = selectedWordIds.value.indexOf(id);
  if (idx > -1) {
    selectedWordIds.value.splice(idx, 1);
  } else if (selectedWordIds.value.length < 20) {
    selectedWordIds.value.push(id);
  } else {
    alert('Max 20 words allowed');
  }
};

const selectAllWords = () => {
  selectedWordIds.value = drawnWords.value.slice(0, 20).map((word) => word.id);
};

const handleGenerate = async () => {
  submitting.value = true;
  try {
    const payload = {
      ...genForm,
      wordIds: selectedWordIds.value
    };
    const accepted = await api.post<GenerationJobAccepted>('/api/generation-jobs/article-preview', payload);
    const data = await waitForGenerationJob<GenerateArticleResponse>(accepted);
    currentArticle.value = normalizeArticle(data);
    viewMode.value = 'reader';
    activeTab.value = data.outputMode === 'dialogue' ? 'dialogue' : 'article';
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

const playAudio = async () => {
  if (playing.value || !currentArticle.value) return;

  playing.value = true;
  try {
    const payload = {
      articleId: currentArticle.value.id,
      sourceKind: activeTab.value === 'article' ? 'content' : 'dialogue'
    };
    const data = await api.post<SpeechResponse>('/api/audio/speech', payload);
    if (audioPlayer.value) {
      audioPlayer.value.src = `${import.meta.env.VITE_API_BASE_URL || 'http://localhost:5071'}${data.url}`;
      await audioPlayer.value.play();
    }
  } catch (err) {
    alert('Audio generation failed');
    playing.value = false;
  }
};

const playSentenceAudio = async (text: string) => {
  try {
    const payload = { text };
    const data = await api.post<SpeechResponse>('/api/audio/speech', payload);
    const audio = new Audio(`${import.meta.env.VITE_API_BASE_URL || 'http://localhost:5071'}${data.url}`);
    await audio.play();
  } catch (err) {
    console.error(err);
  }
};

const articleSentences = computed(() => {
  return currentArticle.value?.article?.sentenceAnalyses || [];
});

const dialogueLines = computed(() => {
  return currentArticle.value?.dialogue?.sentenceAnalyses || [];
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
    currentArticle.value = normalizeArticle(data);
    fetchArticles();
  } catch (err) {
    alert(err);
  } finally {
    submitting.value = false;
  }
};

const timelineDates = computed(() => {
  const map = new Map<string, { words: DrawnWord[], articles: ArticleSummary[] }>();
  
  const addDate = (dateStr: string) => {
    const d = new Date(dateStr).toLocaleDateString();
    if (!map.has(d)) map.set(d, { words: [], articles: [] });
    return d;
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
  const todayStr = new Date().toLocaleDateString();
  
  return sortedDates.map(date => ({
    date,
    isToday: date === todayStr,
    words: map.get(date)!.words,
    articles: map.get(date)!.articles
  }));
});

onMounted(() => {
  fetchArticles();
  fetchDrawnWords();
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
</style>
