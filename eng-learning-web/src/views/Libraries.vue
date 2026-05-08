<template>
  <div class="libraries-page">
    <header class="page-header">
      <div>
        <h1>{{ $t('library.title') }}</h1>
        <p>{{ $t('library.subtitle') }}</p>
      </div>
      <button @click="fetchLibraries" class="refresh-btn">
        <RefreshCw :size="18" :class="{ 'spinning': loading }" />
      </button>
    </header>

    <div v-if="loading && !libraries.length" class="loading-state">
      <div class="loader-large"></div>
      <p>{{ $t('common.loading') }}</p>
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
          </div>
        </div>

        <div class="progress-section">
          <div class="progress-labels">
            <span>{{ lib.learnedWords }} {{ $t('library.learned') }}</span>
            <span>{{ lib.totalWords }} {{ $t('library.total') }}</span>
          </div>
          <div class="progress-bar-container">
            <div 
              class="progress-bar" 
              :style="{ width: (lib.learnedWords / lib.totalWords * 100) + '%' }"
            ></div>
          </div>
          <p class="remaining">{{ lib.remainingWords }} {{ $t('library.remaining') }}</p>
        </div>

        <div class="card-actions">
          <button @click="openDrawModal(lib)" class="btn secondary">
            <Dices :size="18" />
            <span>{{ $t('library.drawBtn') }}</span>
          </button>
          <button @click="openAiSelectModal(lib)" class="btn primary">
            <Sparkles :size="18" />
            <span>{{ $t('library.aiSelectBtn') }}</span>
          </button>
        </div>
      </div>
    </div>

    <!-- Draw Random Modal -->
    <div v-if="activeModal === 'draw'" class="modal-overlay" @click.self="closeModal">
      <div class="modal-content fade-in">
        <div class="modal-header">
          <h2>{{ $t('library.drawTitle') }}</h2>
          <button @click="closeModal" class="close-btn"><X :size="20" /></button>
        </div>
        <div class="modal-body">
          <p>{{ $t('common.back') }} <strong>{{ selectedLibrary?.name }}</strong></p>
          <div class="form-group">
            <label>{{ $t('library.drawTitle') }} (1-200)</label>
            <input type="number" v-model="drawForm.count" min="1" max="200" class="modal-input">
          </div>
        </div>
        <div class="modal-footer">
          <button @click="closeModal" class="btn text">{{ $t('common.cancel') }}</button>
          <button @click="handleDraw" :disabled="submitting" class="btn primary">
            <span v-if="!submitting">{{ $t('library.drawNow') }}</span>
            <span v-else class="loader"></span>
          </button>
        </div>
      </div>
    </div>

    <!-- AI Select Modal -->
    <div v-if="activeModal === 'ai'" class="modal-overlay" @click.self="closeModal">
      <div class="modal-content fade-in">
        <div class="modal-header">
          <h2>{{ $t('library.aiSelectTitle') }}</h2>
          <button @click="closeModal" class="close-btn"><X :size="20" /></button>
        </div>
        <div class="modal-body">
          <p>{{ $t('library.aiSelectTitle') }} <strong>{{ selectedLibrary?.name }}</strong></p>
          
          <div class="form-grid">
            <div class="form-group">
              <label>{{ $t('library.count') }} (1-100)</label>
              <input type="number" v-model="aiForm.count" min="1" max="100" class="modal-input">
            </div>
            <div class="form-group">
              <label>{{ $t('library.difficulty') }}</label>
              <select v-model="aiForm.difficultyLevel" class="modal-input">
                <option :value="1">{{ $t('library.difficultyLevels.basic') }}</option>
                <option :value="2">{{ $t('library.difficultyLevels.elementary') }}</option>
                <option :value="3">{{ $t('library.difficultyLevels.intermediate') }}</option>
                <option :value="4">{{ $t('library.difficultyLevels.advanced') }}</option>
              </select>
            </div>
          </div>

          <div class="form-group">
            <label>{{ $t('library.topic') }}</label>
            <input type="text" v-model="aiForm.topic" :placeholder="$t('library.topic')" class="modal-input">
          </div>

          <div class="form-group">
            <label>{{ $t('study.mode') }}</label>
            <select v-model="aiForm.outputMode" class="modal-input">
              <option value="both">{{ $t('study.both') }}</option>
              <option value="article">{{ $t('study.onlyArticle') }}</option>
              <option value="dialogue">{{ $t('study.onlyDialogue') }}</option>
            </select>
          </div>
        </div>
        <div class="modal-footer">
          <button @click="closeModal" class="btn text">{{ $t('common.cancel') }}</button>
          <button @click="handleAiSelect" :disabled="submitting" class="btn primary">
            <span v-if="!submitting">{{ $t('library.aiSelectBtn') }}</span>
            <span v-else class="loader"></span>
          </button>
        </div>
      </div>
    </div>

    <!-- Success Result Modal -->
    <div v-if="drawnWordsResult" class="modal-overlay" @click.self="drawnWordsResult = null">
      <div class="modal-content fade-in result-modal">
        <div class="modal-header">
          <h2>{{ $t('exam.correct') }}!</h2>
          <button @click="drawnWordsResult = null" class="close-btn"><X :size="20" /></button>
        </div>
        <div class="modal-body">
          <div class="success-icon">
            <CheckCircle :size="48" />
          </div>
          <p class="success-msg">{{ $t('exam.resultSummary', { total: drawnWordsResult.words.length, correct: drawnWordsResult.words.length }) }}</p>
          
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
              <RefreshCw :size="16" :class="{ 'spinning': submitting }" />
              <span>重新生成</span>
            </button>
            <button @click="saveAiPreview" :disabled="submitting" class="btn primary">
              <span v-if="!submitting">满意，保存入库</span>
              <span v-else class="loader"></span>
            </button>
          </template>
          <router-link v-else to="/study" class="btn primary full">{{ $t('common.study') }}</router-link>
        </div>
      </div>
    </div>
  </div>
</template>

<script setup lang="ts">
import { ref, onMounted, reactive } from 'vue';
import api from '../api/client';
import type { AiSelectWordsResponse, DrawWordsResponse, Library } from '../types/api';
import { 
  BookText, 
  Dices, 
  Sparkles, 
  X, 
  CheckCircle, 
  RefreshCw 
} from 'lucide-vue-next';

const libraries = ref<Library[]>([]);
const loading = ref(true);
const submitting = ref(false);
const activeModal = ref<'draw' | 'ai' | null>(null);
const selectedLibrary = ref<Library | null>(null);
const drawnWordsResult = ref<any>(null);
const aiPreview = ref<AiSelectWordsResponse | null>(null);

const drawForm = reactive({
  count: 10
});

const aiForm = reactive({
  count: 10,
  topic: '',
  outputMode: 'both',
  difficultyLevel: 2
});

const fetchLibraries = async () => {
  loading.value = true;
  try {
    const data = await api.get<Library[]>('/api/libraries');
    libraries.value = data;
  } catch (err) {
    console.error(err);
  } finally {
    loading.value = false;
  }
};

const openDrawModal = (lib: Library) => {
  selectedLibrary.value = lib;
  activeModal.value = 'draw';
};

const openAiSelectModal = (lib: Library) => {
  selectedLibrary.value = lib;
  activeModal.value = 'ai';
  aiPreview.value = null;
};

const closeModal = () => {
  activeModal.value = null;
};

const handleDraw = async () => {
  if (!selectedLibrary.value) return;
  submitting.value = true;
  try {
    const data = await api.post<DrawWordsResponse>(`/api/libraries/${selectedLibrary.value.id}/draw`, {
      count: drawForm.count
    });
    drawnWordsResult.value = data;
    aiPreview.value = null;
    closeModal();
    fetchLibraries();
  } catch (err) {
    alert(err);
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
  } catch (err) {
    alert(err);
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
    fetchLibraries();
  } catch (err) {
    alert(err);
  } finally {
    submitting.value = false;
  }
};

onMounted(fetchLibraries);
</script>

<style scoped>
.libraries-page {
  display: flex;
  flex-direction: column;
  gap: var(--spacing-xl);
}

.page-header {
  display: flex;
  justify-content: space-between;
  align-items: center;
}

.refresh-btn {
  background: white;
  width: 40px;
  height: 40px;
  border-radius: var(--radius-md);
  box-shadow: var(--shadow-sm);
  display: grid;
  place-items: center;
  color: var(--text-muted);
}

.refresh-btn:hover {
  color: var(--primary);
  box-shadow: var(--shadow-md);
}

.spinning {
  animation: rotation 1s linear infinite;
}

.libraries-grid {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(340px, 1fr));
  gap: var(--spacing-lg);
}

@media (max-width: 480px) {
  .libraries-grid {
    grid-template-columns: 1fr;
  }
}

.library-card {
  background: var(--bg-card);
  padding: var(--spacing-lg);
  border-radius: var(--radius-lg);
  box-shadow: var(--shadow-sm);
  display: flex;
  flex-direction: column;
  gap: var(--spacing-lg);
  border: 1px solid var(--border);
  transition: all 0.3s;
}

.library-card:hover {
  transform: translateY(-4px);
  box-shadow: var(--shadow-md);
  border-color: var(--primary-light);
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

.library-details .source {
  font-size: 0.8rem;
  color: var(--text-light);
}

.progress-section {
  display: flex;
  flex-direction: column;
  gap: var(--spacing-xs);
}

.progress-labels {
  display: flex;
  justify-content: space-between;
  font-size: 0.85rem;
  font-weight: 500;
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
  border-radius: var(--radius-full);
  transition: width 0.5s ease-out;
}

.remaining {
  font-size: 0.75rem;
  color: var(--text-muted);
  text-align: right;
}

.card-actions {
  display: grid;
  grid-template-columns: 1fr 1fr;
  gap: var(--spacing-md);
  margin-top: auto;
}

.btn {
  display: flex;
  align-items: center;
  justify-content: center;
  gap: var(--spacing-sm);
  padding: 10px;
  border-radius: var(--radius-md);
  font-weight: 600;
  font-size: 0.9rem;
}

.btn.primary { background: var(--primary); color: white; }
.btn.primary:hover { background: var(--primary-hover); }

.btn.secondary { background: var(--primary-light); color: var(--primary); }
.btn.secondary:hover { background: #d0d7ff; }

.btn.text { background: transparent; color: var(--text-muted); }
.btn.text:hover { background: var(--bg-app); }

.btn.full { width: 100%; padding: 14px; }

/* Modal Styles */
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
  max-width: 500px;
  border-radius: var(--radius-lg);
  box-shadow: var(--shadow-lg);
  overflow: hidden;
}

.modal-header {
  padding: var(--spacing-lg);
  border-bottom: 1px solid var(--border);
  display: flex;
  justify-content: space-between;
  align-items: center;
}

.close-btn {
  background: transparent;
  color: var(--text-light);
}

.close-btn:hover { color: var(--danger); }

.modal-body {
  padding: var(--spacing-lg);
  display: flex;
  flex-direction: column;
  gap: var(--spacing-lg);
}

.modal-footer {
  padding: var(--spacing-lg);
  border-top: 1px solid var(--border);
  display: flex;
  justify-content: flex-end;
  gap: var(--spacing-md);
}

.form-group {
  display: flex;
  flex-direction: column;
  gap: var(--spacing-sm);
}

.form-group label {
  font-size: 0.85rem;
  font-weight: 600;
}

.modal-input {
  width: 100%;
  padding: 12px;
  border-radius: var(--radius-md);
  background: var(--bg-input);
  border: 1px solid transparent;
}

.form-grid {
  display: grid;
  grid-template-columns: 1fr 1fr;
  gap: var(--spacing-md);
}

.result-modal {
  max-width: 600px;
}

.success-icon {
  display: flex;
  justify-content: center;
  color: var(--success);
  margin-bottom: var(--spacing-md);
}

.success-msg {
  text-align: center;
  font-weight: 500;
  margin-bottom: var(--spacing-lg);
}

.word-chips {
  display: flex;
  flex-wrap: wrap;
  gap: var(--spacing-sm);
  max-height: 300px;
  overflow-y: auto;
  padding: 4px;
}

.word-chip {
  background: var(--bg-app);
  padding: 8px 12px;
  border-radius: var(--radius-full);
  display: flex;
  flex-direction: column;
  align-items: center;
  border: 1px solid var(--border);
}

.word-chip .en {
  font-weight: 700;
  color: var(--text-main);
  font-size: 0.9rem;
}

.word-chip .zh {
  font-size: 0.75rem;
  color: var(--text-muted);
}

.word-chip .example-en,
.word-chip .example-zh {
  width: 100%;
  margin-top: 6px;
  font-size: 0.75rem;
  line-height: 1.35;
  text-align: left;
}

.word-chip .example-en {
  color: var(--text-main);
}

.word-chip .example-zh {
  color: var(--text-muted);
}

.loader {
  width: 18px;
  height: 18px;
  border: 2px solid white;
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
  .libraries-page { gap: 14px; }
  .page-header { gap: 8px; flex-wrap: wrap; }
  .page-header h1 { font-size: 1.25rem; line-height: 1.25; }
  .page-header p { font-size: 0.82rem; }
  .refresh-btn {
    width: 34px;
    height: 34px;
    border-radius: 10px;
  }
  .libraries-grid {
    grid-template-columns: 1fr;
    gap: 10px;
  }
  .library-card {
    padding: 14px;
    gap: 10px;
    border-radius: 14px;
  }
  .library-info { gap: 10px; }
  .library-icon {
    width: 40px;
    height: 40px;
    border-radius: 10px;
  }
  .library-icon svg { width: 20px; height: 20px; }
  .library-details h3 { font-size: 1rem; }
  .library-details .source { font-size: 0.72rem; }
  .progress-labels { font-size: 0.78rem; }
  .progress-bar-container { height: 6px; }
  .remaining { font-size: 0.7rem; }
  .card-actions { gap: 8px; }
  .btn { padding: 8px; font-size: 0.85rem; gap: 6px; border-radius: 10px; }
  .btn svg { width: 16px; height: 16px; }

  /* Modal compaction on mobile */
  .modal-overlay { padding: 8px; }
  .modal-content {
    max-width: 100%;
    border-radius: 14px;
  }
  .modal-header,
  .modal-body,
  .modal-footer {
    padding: 14px;
  }
  .modal-body { gap: 12px; }
  .modal-header h2 { font-size: 1.05rem; }
  .modal-input { padding: 10px; font-size: 0.95rem; }
  .form-group label { font-size: 0.78rem; }
  .form-grid {
    grid-template-columns: 1fr 1fr;
    gap: 10px;
  }
  .modal-footer { gap: 8px; }
  .word-chips {
    max-height: 50vh;
    gap: 6px;
  }
  .word-chip { padding: 6px 10px; }
  .word-chip .en { font-size: 0.85rem; }
  .word-chip .zh { font-size: 0.7rem; }
  .word-chip .example-en, .word-chip .example-zh { font-size: 0.7rem; }
  .success-icon svg { width: 36px; height: 36px; }
  .success-msg { margin-bottom: 10px; font-size: 0.9rem; }
}
</style>
