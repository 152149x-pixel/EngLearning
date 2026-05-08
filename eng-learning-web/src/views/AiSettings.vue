<template>
  <div class="settings-page">
    <header class="page-header">
      <div>
        <h1>设置</h1>
        <p>在这里管理 AI 与 TTS。保存后，学习页、练习页、听力页都会使用这里的生效配置。</p>
      </div>
      <button
        type="button"
        class="secondary-btn"
        :disabled="loading || aiSaving || speechSaving"
        @click="loadAll"
      >
        {{ loading ? '刷新中...' : '刷新设置' }}
      </button>
    </header>

    <div v-if="loading" class="state-card">正在加载设置...</div>

    <template v-else>
      <div v-if="speechLoadError && aiLoadError" class="state-card error">
        {{ speechLoadError }}<br>
        {{ aiLoadError }}
      </div>

      <template v-else>
        <section v-if="speechCatalog" class="section-stack">
          <div class="section-head">
            <div>
              <h2>语音设置</h2>
              <p>保留原有 Mimo TTS，同时支持新的 Qwen TTS。这里的设置会影响朗读、发音和缓存复用。</p>
            </div>
          </div>

          <div class="summary-grid">
            <article class="summary-card">
              <div class="summary-label">当前生效 TTS</div>
              <div class="summary-value">
                {{ speechCatalog.effectiveSettings.isAvailable ? speechCatalog.effectiveSettings.providerName : '不可用' }}
              </div>
              <p class="summary-note">
                {{ speechCatalog.effectiveSettings.model }} / {{ speechCatalog.effectiveSettings.responseFormat }}
              </p>
            </article>

            <article class="summary-card">
              <div class="summary-label">当前音色</div>
              <div class="summary-value">{{ speechCatalog.effectiveSettings.voice || '未设置' }}</div>
              <p class="summary-note">同一 provider 与同一音色命中缓存时，会直接复用之前生成的音频文件。</p>
            </article>

            <article class="summary-card">
              <div class="summary-label">最近保存时间</div>
              <div class="summary-value small">{{ formatDate(speechCatalog.userSettings.updatedAt) }}</div>
              <p class="summary-note">不同 provider 会按各自目录保存音频，不会互相覆盖。</p>
            </article>
          </div>

          <div class="panel">
            <div v-if="speechLoadError" class="feedback error">{{ speechLoadError }}</div>

            <form class="settings-form" @submit.prevent="saveSpeechSettings">
              <div class="field-grid">
                <label class="field">
                  <span>TTS 提供者</span>
                  <select v-model="speechForm.providerId" required>
                    <option
                      v-for="provider in speechCatalog.providers"
                      :key="provider.id"
                      :value="provider.id"
                      :disabled="!provider.isAvailable"
                    >
                      {{ provider.name }}{{ provider.isAvailable ? '' : '（不可用）' }}
                    </option>
                  </select>
                </label>

                <div class="field">
                  <span>Voice</span>
                  <button
                    type="button"
                    class="voice-slot"
                    :class="{ active: selectedVoiceSlot === 'voice' }"
                    @click="selectedVoiceSlot = 'voice'"
                  >
                    <span class="voice-slot-name">Voice</span>
                    <span class="selected-voice">{{ voiceDisplayName(speechForm.voice) }}</span>
                  </button>
                </div>

                <div class="field">
                  <span>Male Voice</span>
                  <button
                    type="button"
                    class="voice-slot"
                    :class="{ active: selectedVoiceSlot === 'maleVoice' }"
                    @click="selectedVoiceSlot = 'maleVoice'"
                  >
                    <span class="voice-slot-name">Male Voice</span>
                    <span class="selected-voice">{{ voiceDisplayName(speechForm.maleVoice) }}</span>
                  </button>
                </div>

                <div class="field">
                  <span>Female Voice</span>
                  <button
                    type="button"
                    class="voice-slot"
                    :class="{ active: selectedVoiceSlot === 'femaleVoice' }"
                    @click="selectedVoiceSlot = 'femaleVoice'"
                  >
                    <span class="voice-slot-name">Female Voice</span>
                    <span class="selected-voice">{{ voiceDisplayName(speechForm.femaleVoice) }}</span>
                  </button>
                </div>
                <label class="field">
                  <span>Speed</span>
                  <input v-model.number="speechForm.speed" type="number" min="0.5" max="2" step="0.05">
                </label>
              </div>

              <div v-if="selectedSpeechProvider" class="provider-meta">
                <div><strong>说明：</strong>{{ selectedSpeechProvider.description || '无' }}</div>
                <div><strong>模型：</strong>{{ selectedSpeechProvider.model }}</div>
                <div><strong>默认音色：</strong>{{ selectedSpeechProvider.defaultVoice || '无' }}</div>
              </div>

              <div v-if="selectedSpeechProvider?.voices.length" class="voice-list">
                <div
                  v-for="voice in selectedSpeechProvider.voices"
                  :key="voice.id"
                  class="voice-option"
                  :class="{ active: isVoiceAssigned(voice.id), selected: currentVoiceSlotValue === voice.id }"
                  @click="assignSelectedVoice(voice.id)"
                >
                  <button type="button" class="voice-choice">
                    <span class="voice-chip">
                      {{ voice.name }}<span v-if="voice.gender"> / {{ voice.gender }}</span>
                    </span>
                  </button>
                  <button
                    v-if="voice.previewUrl"
                    type="button"
                    class="preview-btn"
                    title="Preview"
                    aria-label="Preview"
                    @click.stop="playVoicePreview(voice.previewUrl)"
                  >
                    <Volume2 :size="16" />
                  </button>
                </div>
              </div>

              <div v-if="speechSuccessMessage" class="feedback success">{{ speechSuccessMessage }}</div>
              <div v-if="speechError" class="feedback error">{{ speechError }}</div>

              <div class="form-actions">
                <button type="button" class="secondary-btn" :disabled="speechSaving" @click="resetSpeechForm">
                  重置
                </button>
                <button type="submit" class="primary-btn" :disabled="speechSaving || !speechCatalog.providers.length">
                  {{ speechSaving ? '保存中...' : '保存语音设置' }}
                </button>
              </div>
            </form>
          </div>
        </section>

        <section v-if="aiCatalog" class="section-stack">
          <div class="section-head">
            <div>
              <h2>AI 设置</h2>
              <p>可以保存多套 OpenAI 兼容配置，每套都支持不同的 URL、Key、Model，并选择其中一套作为当前个人配置。</p>
            </div>
          </div>

          <div class="summary-grid">
            <article class="summary-card">
              <div class="summary-label">当前生效 AI</div>
              <div class="summary-value">
                {{ aiCatalog.effectiveSettings.isAvailable ? aiCatalog.effectiveSettings.sourceName : '不可用' }}
              </div>
              <p class="summary-note">
                {{ aiCatalog.effectiveSettings.model }} / {{ aiCatalog.effectiveSettings.baseUrl }}
              </p>
            </article>

            <article class="summary-card">
              <div class="summary-label">当前个人配置</div>
              <div class="summary-value">{{ selectedAiProvider?.name || '未选择' }}</div>
              <p class="summary-note">
                {{ selectedAiProviderHasKey ? `已配置 Key：${selectedAiProviderMaskedKey}` : '当前个人配置未保存 Key，将回退到服务端默认 AI。' }}
              </p>
            </article>

            <article class="summary-card">
              <div class="summary-label">最近保存时间</div>
              <div class="summary-value small">{{ formatDate(aiCatalog.userSettings.updatedAt) }}</div>
              <p class="summary-note">
                {{ aiCatalog.effectiveSettings.usesServerManagedApiKey ? '当前生效的是服务端托管密钥。' : '当前生效的是个人 AI 配置。' }}
              </p>
            </article>
          </div>

          <div class="panel">
            <div v-if="aiLoadError" class="feedback error">{{ aiLoadError }}</div>

            <div v-if="aiCatalog.presets.length" class="preset-grid">
              <article v-for="preset in aiCatalog.presets" :key="preset.id" class="preset-card">
                <div class="preset-top">
                  <div>
                    <h3>{{ preset.name }}</h3>
                    <p>{{ preset.description }}</p>
                  </div>
                  <button type="button" class="secondary-btn" @click="applyAiPreset(preset)">套用</button>
                </div>

                <dl class="preset-meta">
                  <div>
                    <dt>状态</dt>
                    <dd>{{ preset.isAvailable ? '可直接使用' : '仅作模板' }}</dd>
                  </div>
                  <div>
                    <dt>Base URL</dt>
                    <dd>{{ preset.baseUrl }}</dd>
                  </div>
                  <div>
                    <dt>Model</dt>
                    <dd>{{ preset.model }}</dd>
                  </div>
                </dl>
              </article>
            </div>

            <form class="settings-form" @submit.prevent="saveAiSettings">
              <div class="multi-provider-panel">
                <div class="multi-provider-head">
                  <div>
                    <h3>OpenAI API 配置</h3>
                    <p>每一套配置都单独保存 URL、Key、Model 等参数，保存时以当前选中的这一套作为生效个人配置。</p>
                  </div>
                  <button type="button" class="secondary-btn" @click="addAiProvider">添加一套</button>
                </div>

                <div class="provider-tabs">
                  <button
                    v-for="provider in aiProviders"
                    :key="provider.id"
                    type="button"
                    class="voice-chip"
                    :class="{ active: provider.id === selectedAiProviderId }"
                    @click="selectAiProvider(provider.id)"
                  >
                    {{ provider.name || provider.id }}
                  </button>
                </div>

                <div v-if="selectedAiProvider" class="provider-editor">
                  <div class="field-grid">
                    <label class="field">
                      <span>名称</span>
                      <input v-model="selectedAiProvider.name" type="text" required>
                    </label>

                    <label class="field">
                      <span>API Key</span>
                      <input
                        v-model="selectedAiProvider.apiKey"
                        type="password"
                        autocomplete="off"
                        :placeholder="selectedAiProvider.maskedApiKey || 'sk-...'"
                      >
                      <small v-if="selectedAiProvider.maskedApiKey">已保存：{{ selectedAiProvider.maskedApiKey }}</small>
                    </label>
                  </div>

                  <label class="field checkbox-field">
                    <input v-model="selectedAiProvider.clearApiKey" type="checkbox">
                    <span>清空这一套 API Key</span>
                  </label>

                  <div class="field-grid">
                    <label class="field">
                      <span>Base URL</span>
                      <input v-model="selectedAiProvider.baseUrl" type="url" required>
                    </label>

                    <label class="field">
                      <span>Model</span>
                      <input v-model="selectedAiProvider.model" type="text" required>
                    </label>
                  </div>

                  <div class="field-grid">
                    <label class="field">
                      <span>API Format</span>
                      <select v-model="selectedAiProvider.apiFormat">
                        <option value="Responses">Responses</option>
                        <option value="ChatCompletions">ChatCompletions</option>
                      </select>
                    </label>

                    <label class="field">
                      <span>Endpoint Path</span>
                      <input v-model="selectedAiProvider.endpointPath" type="text" placeholder="/v1/chat/completions">
                    </label>
                  </div>

                  <div class="field-grid">
                    <label class="field">
                      <span>Max Tokens</span>
                      <input v-model.number="selectedAiProvider.maxTokens" type="number" min="200" max="25600" required>
                    </label>

                    <label class="field">
                      <span>Temperature</span>
                      <input v-model.number="selectedAiProvider.temperature" type="number" min="0" max="2" step="0.1" required>
                    </label>
                  </div>

                  <div class="field-grid">
                    <label class="field">
                      <span>Timeout Seconds</span>
                      <input v-model.number="selectedAiProvider.timeoutSeconds" type="number" min="5" max="600" required>
                    </label>
                  </div>

                  <label class="field checkbox-field">
                    <input v-model="selectedAiProvider.useJsonResponseFormat" type="checkbox">
                    <span>使用 JSON Response Format</span>
                  </label>

                  <div class="provider-meta">
                    <div><strong>当前套用到：</strong>{{ selectedAiProvider.id === aiCatalog.userSettings.selectedProviderId ? '当前生效个人配置' : '待保存后生效' }}</div>
                    <div><strong>当前 Key 状态：</strong>{{ selectedAiProviderHasKey ? '已配置' : '未配置' }}</div>
                  </div>

                  <div class="form-actions">
                    <button type="button" class="secondary-btn" :disabled="testingAi" @click="testSelectedAiProvider">
                      {{ testingAi ? '测试中...' : '测试当前模型' }}
                    </button>
                    <button
                      v-if="aiProviders.length > 1"
                      type="button"
                      class="secondary-btn"
                      @click="removeAiProvider(selectedAiProvider.id)"
                    >
                      删除这套配置
                    </button>
                  </div>

                  <div v-if="aiTestResult" class="feedback" :class="aiTestResult.success ? 'success' : 'error'">
                    <strong>{{ aiTestResult.success ? '模型测试成功' : '模型测试失败' }}</strong>
                    <p>{{ aiTestResult.sourceName }} / {{ aiTestResult.model }} / {{ aiTestResult.elapsedMilliseconds }} ms</p>
                    <p v-if="aiTestResult.output">{{ aiTestResult.output }}</p>
                    <p v-if="aiTestResult.error">{{ aiTestResult.error }}</p>
                  </div>
                </div>
              </div>

              <div v-if="aiSuccessMessage" class="feedback success">{{ aiSuccessMessage }}</div>
              <div v-if="aiError" class="feedback error">{{ aiError }}</div>

              <div class="form-actions">
                <button type="button" class="secondary-btn" :disabled="aiSaving" @click="resetAiForm">
                  重置
                </button>
                <button type="submit" class="primary-btn" :disabled="aiSaving || !selectedAiProvider">
                  {{ aiSaving ? '保存中...' : '保存 AI 设置' }}
                </button>
              </div>
            </form>
          </div>
        </section>
      </template>
    </template>
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted, reactive, ref, watch } from 'vue'
import { Volume2 } from 'lucide-vue-next'
import api from '../api/client'
import type {
  AiSettingsCatalogResponse,
  AiSettingsPreset,
  SaveUserAiProviderRequest,
  SaveUserAiSettingsRequest,
  SaveUserSpeechSettingsRequest,
  SpeechProviderOption,
  SpeechSettingsCatalogResponse,
  TestAiModelResponse,
  UserAiSettings,
  UserAiProvider,
} from '../types/api'

interface AiProviderFormState {
  id: string
  name: string
  apiKey: string
  maskedApiKey?: string | null
  baseUrl: string
  model: string
  apiFormat: string
  endpointPath: string
  maxTokens: number
  temperature: number
  useJsonResponseFormat: boolean
  timeoutSeconds: number
  clearApiKey: boolean
}

interface SpeechFormState {
  providerId: string
  voice: string
  maleVoice: string
  femaleVoice: string
  speed: number
}

type SpeechVoiceSlot = 'voice' | 'maleVoice' | 'femaleVoice'

const loading = ref(true)
const aiSaving = ref(false)
const speechSaving = ref(false)
const testingAi = ref(false)

const aiCatalog = ref<AiSettingsCatalogResponse | null>(null)
const speechCatalog = ref<SpeechSettingsCatalogResponse | null>(null)

const aiLoadError = ref('')
const speechLoadError = ref('')
const aiError = ref('')
const speechError = ref('')
const aiSuccessMessage = ref('')
const speechSuccessMessage = ref('')
const aiTestResult = ref<TestAiModelResponse | null>(null)

const speechForm = reactive<SpeechFormState>({
  providerId: '',
  voice: '',
  maleVoice: '',
  femaleVoice: '',
  speed: 1,
})

const selectedVoiceSlot = ref<SpeechVoiceSlot>('voice')

const aiProviders = ref<AiProviderFormState[]>([])
const selectedAiProviderId = ref('default')

const selectedSpeechProvider = computed<SpeechProviderOption | null>(() => {
  return speechCatalog.value?.providers.find((provider) => provider.id === speechForm.providerId) ?? null
})

const currentVoiceSlotValue = computed(() => speechForm[selectedVoiceSlot.value])

const assignSelectedVoice = (voiceId: string) => {
  speechForm[selectedVoiceSlot.value] = voiceId
  speechError.value = ''
  speechSuccessMessage.value = ''
}

const isVoiceAssigned = (voiceId: string) => {
  return speechForm.voice === voiceId || speechForm.maleVoice === voiceId || speechForm.femaleVoice === voiceId
}

const voiceDisplayName = (voiceId: string) => {
  if (!voiceId) {
    return '未选择'
  }

  const voice = selectedSpeechProvider.value?.voices.find((item) => item.id === voiceId)
  return voice ? `${voice.name}${voice.gender ? ` · ${voice.gender}` : ''}` : voiceId
}

const selectedAiProvider = computed<AiProviderFormState | null>(() => {
  return aiProviders.value.find((provider) => provider.id === selectedAiProviderId.value) ?? aiProviders.value[0] ?? null
})

const selectedAiProviderHasKey = computed(() => {
  const provider = selectedAiProvider.value
  return Boolean(provider && (provider.apiKey.trim() || provider.maskedApiKey))
})

const selectedAiProviderMaskedKey = computed(() => {
  const provider = selectedAiProvider.value
  if (!provider) {
    return '未配置'
  }

  return provider.apiKey.trim() ? '本次输入的新 Key' : provider.maskedApiKey || '未配置'
})

watch(
  () => speechForm.providerId,
  (nextProviderId, previousProviderId) => {
    if (!nextProviderId || !speechCatalog.value) {
      return
    }

    const provider = speechCatalog.value.providers.find((item) => item.id === nextProviderId)
    if (!provider) {
      return
    }

    const knownVoiceIds = new Set(provider.voices.map((voice) => voice.id))
    if (
      !speechForm.voice ||
      previousProviderId !== nextProviderId ||
      (knownVoiceIds.size > 0 && !knownVoiceIds.has(speechForm.voice))
    ) {
      speechForm.voice = provider.defaultVoice || provider.voices[0]?.id || speechForm.voice
    }
  },
)

const createProviderFromSettings = (settings: UserAiSettings): UserAiProvider => ({
  id: settings.selectedProviderId || 'default',
  name: 'Personal AI 1',
  hasApiKey: settings.hasUserApiKey,
  maskedApiKey: settings.maskedApiKey,
  baseUrl: settings.baseUrl,
  model: settings.model,
  apiFormat: settings.apiFormat,
  endpointPath: settings.endpointPath,
  maxTokens: settings.maxTokens,
  temperature: settings.temperature,
  useJsonResponseFormat: settings.useJsonResponseFormat,
  timeoutSeconds: settings.timeoutSeconds,
})

const toProviderForm = (provider: UserAiProvider): AiProviderFormState => ({
  id: provider.id,
  name: provider.name,
  apiKey: '',
  maskedApiKey: provider.maskedApiKey,
  baseUrl: provider.baseUrl,
  model: provider.model,
  apiFormat: provider.apiFormat,
  endpointPath: provider.endpointPath,
  maxTokens: provider.maxTokens,
  temperature: provider.temperature,
  useJsonResponseFormat: provider.useJsonResponseFormat,
  timeoutSeconds: provider.timeoutSeconds,
  clearApiKey: false,
})

const applyAiUserSettings = (settings: UserAiSettings) => {
  aiProviders.value = (settings.providers?.length ? settings.providers : [createProviderFromSettings(settings)]).map(toProviderForm)
  selectedAiProviderId.value = settings.selectedProviderId || aiProviders.value[0]?.id || 'default'
}

const selectAiProvider = (id: string) => {
  selectedAiProviderId.value = id
}

const addAiProvider = () => {
  const source = selectedAiProvider.value
  const fallback = aiCatalog.value?.effectiveSettings
  const nextIndex = aiProviders.value.length + 1
  const id = `provider-${Date.now().toString(36)}`

  aiProviders.value.push({
    id,
    name: `Personal AI ${nextIndex}`,
    apiKey: '',
    maskedApiKey: null,
    baseUrl: source?.baseUrl || fallback?.baseUrl || 'https://api.openai.com',
    model: source?.model || fallback?.model || 'gpt-4.1',
    apiFormat: source?.apiFormat || fallback?.apiFormat || 'ChatCompletions',
    endpointPath: source?.endpointPath || fallback?.endpointPath || '',
    maxTokens: source?.maxTokens || fallback?.maxTokens || 1200,
    temperature: source?.temperature ?? fallback?.temperature ?? 0.7,
    useJsonResponseFormat: source?.useJsonResponseFormat ?? fallback?.useJsonResponseFormat ?? false,
    timeoutSeconds: source?.timeoutSeconds || fallback?.timeoutSeconds || 120,
    clearApiKey: false,
  })

  selectedAiProviderId.value = id
}

const removeAiProvider = (id: string) => {
  if (aiProviders.value.length <= 1) {
    return
  }

  aiProviders.value = aiProviders.value.filter((provider) => provider.id !== id)
  if (selectedAiProviderId.value === id) {
    selectedAiProviderId.value = aiProviders.value[0]?.id || 'default'
  }
}

const applySpeechUserSettings = (catalog: SpeechSettingsCatalogResponse) => {
  speechForm.providerId = catalog.userSettings.providerId
  speechForm.voice = catalog.userSettings.voice
  speechForm.maleVoice = catalog.userSettings.maleVoice
  speechForm.femaleVoice = catalog.userSettings.femaleVoice
  speechForm.speed = catalog.userSettings.speed
}

const applyAiPreset = (preset: AiSettingsPreset) => {
  const provider = selectedAiProvider.value
  if (!provider) {
    return
  }

  provider.baseUrl = preset.baseUrl
  provider.model = preset.model
  provider.apiFormat = preset.apiFormat
  provider.endpointPath = preset.endpointPath
  provider.maxTokens = preset.maxTokens
  provider.temperature = preset.temperature
  provider.useJsonResponseFormat = preset.useJsonResponseFormat
  provider.timeoutSeconds = preset.timeoutSeconds
  provider.clearApiKey = false

  aiError.value = ''
  aiSuccessMessage.value = `已套用预设：${preset.name}`
}

const resetAiForm = () => {
  if (!aiCatalog.value) {
    return
  }

  applyAiUserSettings(aiCatalog.value.userSettings)
  aiError.value = ''
  aiSuccessMessage.value = ''
}

const resetSpeechForm = () => {
  if (!speechCatalog.value) {
    return
  }

  applySpeechUserSettings(speechCatalog.value)
  speechError.value = ''
  speechSuccessMessage.value = ''
}

const loadAll = async () => {
  loading.value = true
  aiLoadError.value = ''
  speechLoadError.value = ''
  aiError.value = ''
  speechError.value = ''
  aiSuccessMessage.value = ''
  speechSuccessMessage.value = ''

  const [aiResult, speechResult] = await Promise.allSettled([
    api.get<AiSettingsCatalogResponse>('/api/ai/settings'),
    api.get<SpeechSettingsCatalogResponse>('/api/audio/settings'),
  ])

  if (aiResult.status === 'fulfilled') {
    aiCatalog.value = aiResult.value
    applyAiUserSettings(aiResult.value.userSettings)
  } else {
    aiLoadError.value = aiResult.reason?.message || '加载 AI 设置失败'
  }

  if (speechResult.status === 'fulfilled') {
    speechCatalog.value = speechResult.value
    applySpeechUserSettings(speechResult.value)
  } else {
    speechLoadError.value = speechResult.reason?.message || '加载语音设置失败'
  }

  loading.value = false
}

const saveAiSettings = async () => {
  const provider = selectedAiProvider.value
  if (!provider) {
    aiError.value = '请先添加至少一套 OpenAI 配置。'
    return
  }

  aiSaving.value = true
  aiError.value = ''
  aiSuccessMessage.value = ''

  const providersPayload: SaveUserAiProviderRequest[] = aiProviders.value.map((item) => ({
    id: item.id,
    name: item.name,
    apiKey: item.apiKey.trim() || null,
    baseUrl: item.baseUrl.trim(),
    model: item.model.trim(),
    apiFormat: item.apiFormat,
    endpointPath: item.endpointPath.trim(),
    maxTokens: Number(item.maxTokens),
    temperature: Number(item.temperature),
    useJsonResponseFormat: item.useJsonResponseFormat,
    timeoutSeconds: Number(item.timeoutSeconds),
    clearApiKey: item.clearApiKey,
  }))

  const payload: SaveUserAiSettingsRequest = {
    apiKey: provider.apiKey.trim() || null,
    baseUrl: provider.baseUrl.trim(),
    model: provider.model.trim(),
    apiFormat: provider.apiFormat,
    endpointPath: provider.endpointPath.trim(),
    maxTokens: Number(provider.maxTokens),
    temperature: Number(provider.temperature),
    useJsonResponseFormat: provider.useJsonResponseFormat,
    timeoutSeconds: Number(provider.timeoutSeconds),
    clearApiKey: provider.clearApiKey,
    selectedProviderId: provider.id,
    providers: providersPayload,
  }

  try {
    const data = await api.put<AiSettingsCatalogResponse, SaveUserAiSettingsRequest>('/api/ai/settings', payload)
    aiCatalog.value = data
    applyAiUserSettings(data.userSettings)
    aiSuccessMessage.value = 'AI 设置已保存'
  } catch (error: any) {
    aiError.value = error.message || '保存 AI 设置失败'
  } finally {
    aiSaving.value = false
  }
}

const testSelectedAiProvider = async () => {
  const provider = selectedAiProvider.value
  if (!provider) {
    return
  }

  testingAi.value = true
  aiTestResult.value = null
  aiError.value = ''

  try {
    aiTestResult.value = await api.post<TestAiModelResponse, { source: string }>('/api/ai/settings/test', {
      source: provider.id,
    })
  } catch (error: any) {
    aiError.value = error.message || 'AI 模型测试失败'
  } finally {
    testingAi.value = false
  }
}

const playVoicePreview = (url: string) => {
  const apiBaseUrl = import.meta.env.VITE_API_BASE_URL || 'http://localhost:5071'
  const audio = new Audio(url.startsWith('http') ? url : `${apiBaseUrl}${url}`)
  audio.play().catch((error) => {
    speechError.value = error?.message || '试听失败'
  })
}

const saveSpeechSettings = async () => {
  speechSaving.value = true
  speechError.value = ''
  speechSuccessMessage.value = ''

  const payload: SaveUserSpeechSettingsRequest = {
    providerId: speechForm.providerId.trim(),
    voice: speechForm.voice.trim() || null,
    maleVoice: speechForm.maleVoice.trim() || null,
    femaleVoice: speechForm.femaleVoice.trim() || null,
    speed: Number(speechForm.speed),
  }

  try {
    const data = await api.put<SpeechSettingsCatalogResponse, SaveUserSpeechSettingsRequest>('/api/audio/settings', payload)
    speechCatalog.value = data
    applySpeechUserSettings(data)
    speechSuccessMessage.value = '语音设置已保存'
  } catch (error: any) {
    speechError.value = error.message || '保存语音设置失败'
  } finally {
    speechSaving.value = false
  }
}

const formatDate = (value?: string | null) => {
  if (!value) {
    return '尚未保存'
  }

  return new Date(value).toLocaleString()
}

onMounted(loadAll)
</script>

<style scoped>
.settings-page {
  display: flex;
  flex-direction: column;
  gap: 24px;
}

.page-header {
  display: flex;
  justify-content: space-between;
  align-items: flex-start;
  gap: 16px;
}

.page-header h1,
.section-head h2,
.multi-provider-head h3,
.preset-top h3 {
  margin: 0;
}

.page-header p,
.section-head p,
.multi-provider-head p,
.preset-top p,
.summary-note {
  margin: 0;
  color: var(--text-muted);
  line-height: 1.6;
}

.section-stack {
  display: flex;
  flex-direction: column;
  gap: 18px;
}

.state-card,
.panel,
.summary-card {
  background: var(--bg-card);
  border-radius: var(--radius-lg);
  padding: 24px;
  box-shadow: var(--shadow-sm);
}

.state-card.error,
.feedback.error {
  color: #b42318;
  background: #fef3f2;
}

.summary-grid {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(220px, 1fr));
  gap: 16px;
}

.summary-label,
.preset-meta dt {
  font-size: 0.85rem;
  color: var(--text-muted);
}

.summary-value {
  margin-top: 8px;
  font-size: 1.35rem;
  font-weight: 700;
  color: var(--text-main);
}

.summary-value.small {
  font-size: 1rem;
}

.settings-form,
.multi-provider-panel,
.provider-editor,
.preset-meta {
  display: flex;
  flex-direction: column;
  gap: 16px;
}

.field-grid,
.summary-grid,
.preset-grid {
  display: grid;
  gap: 16px;
}

.field-grid {
  grid-template-columns: repeat(auto-fit, minmax(240px, 1fr));
}

.field {
  display: flex;
  flex-direction: column;
  gap: 8px;
}

.field span {
  font-weight: 600;
  color: var(--text-main);
}

.field input,
.field select {
  width: 100%;
  border: 1px solid var(--border);
  border-radius: var(--radius-md);
  padding: 12px 14px;
  background: #fff;
  color: var(--text-main);
}

.voice-slot {
  width: 100%;
  display: flex;
  flex-direction: column;
  align-items: flex-start;
  gap: 6px;
  border: 1px solid var(--border);
  border-radius: var(--radius-md);
  padding: 12px 14px;
  background: #fff;
  color: var(--text-main);
  text-align: left;
}

.voice-slot.active {
  border-color: var(--primary);
  box-shadow: 0 0 0 3px rgba(37, 99, 235, 0.12);
}

.voice-slot-name {
  color: var(--text-muted);
  font-size: 0.8rem;
  font-weight: 700;
}

.selected-voice {
  color: var(--text-main);
  font-weight: 700;
}

.field small {
  color: var(--text-muted);
}

.checkbox-field {
  flex-direction: row;
  align-items: center;
}

.checkbox-field input {
  width: 18px;
  height: 18px;
}

.provider-meta {
  display: grid;
  gap: 6px;
  padding: 14px 16px;
  border: 1px solid var(--border);
  border-radius: var(--radius-md);
  background: #f8fafc;
  color: var(--text-muted);
}

.voice-list,
.provider-tabs,
.form-actions {
  display: flex;
  flex-wrap: wrap;
  gap: 10px;
}

.voice-option {
  display: inline-flex;
  align-items: center;
  gap: 8px;
  padding: 4px;
  border: 1px solid var(--border);
  border-radius: var(--radius-md);
  background: #fff;
  cursor: pointer;
}

.voice-option.active {
  border-color: var(--primary);
  background: var(--primary-light);
}

.voice-option.selected {
  box-shadow: inset 0 0 0 2px var(--primary);
}

.voice-choice {
  display: inline-flex;
  align-items: center;
  gap: 8px;
  border: 0;
  background: transparent;
  color: inherit;
  cursor: pointer;
  padding: 0;
}

.mini-btn {
  padding: 6px 8px;
  border-radius: var(--radius-sm);
  background: var(--bg-app);
  color: var(--text-muted);
  font-size: 0.78rem;
  font-weight: 700;
}

.multi-provider-head,
.preset-top {
  display: flex;
  justify-content: space-between;
  align-items: flex-start;
  gap: 16px;
}

.voice-chip,
.preview-btn,
.secondary-btn,
.primary-btn {
  border-radius: var(--radius-md);
  cursor: pointer;
  transition: transform 0.15s ease, box-shadow 0.15s ease;
}

.voice-chip {
  border: 1px solid var(--border);
  background: #fff;
  color: var(--text-main);
  padding: 8px 12px;
}

.voice-chip.active {
  background: var(--primary);
  border-color: var(--primary);
  color: #fff;
}

.preview-btn {
  width: 34px;
  height: 34px;
  display: inline-flex;
  align-items: center;
  justify-content: center;
  border: 1px solid var(--border);
  background: var(--bg-app);
  color: var(--text-main);
}

.preset-grid {
  grid-template-columns: repeat(auto-fit, minmax(280px, 1fr));
  margin-bottom: 24px;
}

.preset-card {
  border: 1px solid var(--border);
  border-radius: var(--radius-lg);
  padding: 18px;
  background: linear-gradient(180deg, rgba(255, 255, 255, 0.96) 0%, rgba(248, 250, 252, 0.92) 100%);
}

.preset-meta {
  margin: 0;
}

.preset-meta div {
  display: grid;
  gap: 4px;
}

.preset-meta dd {
  margin: 0;
  color: var(--text-main);
  word-break: break-all;
}

.feedback {
  border-radius: var(--radius-md);
  padding: 12px 14px;
}

.feedback.success {
  color: #067647;
  background: #ecfdf3;
}

.form-actions {
  justify-content: flex-end;
}

.secondary-btn,
.primary-btn {
  border: none;
  padding: 12px 18px;
}

.secondary-btn {
  background: var(--bg-card);
  color: var(--text-main);
  box-shadow: var(--shadow-sm);
}

.primary-btn {
  background: var(--primary);
  color: #fff;
}

.secondary-btn:hover,
.primary-btn:hover {
  transform: translateY(-1px);
  box-shadow: var(--shadow-md);
}

.secondary-btn:disabled,
.primary-btn:disabled {
  opacity: 0.7;
  cursor: not-allowed;
  transform: none;
}

@media (max-width: 767px) {
  .page-header,
  .multi-provider-head,
  .preset-top,
  .form-actions {
    flex-direction: column;
    align-items: stretch;
  }
}
@media (max-width: 767px) {
  .settings-page { gap: 14px; }
  .page-header h1 { font-size: 1.3rem; line-height: 1.25; }
  .page-header p,
  .section-head p,
  .multi-provider-head p,
  .preset-top p,
  .summary-note { font-size: 0.85rem; }
  .section-stack { gap: 12px; }

  .state-card,
  .panel,
  .summary-card {
    padding: 14px;
    border-radius: 14px;
  }
  .summary-grid {
    grid-template-columns: 1fr 1fr;
    gap: 10px;
  }
  .summary-label { font-size: 0.78rem; }
  .summary-value { font-size: 1.05rem; margin-top: 4px; }
  .summary-value.small { font-size: 0.92rem; }

  .settings-form,
  .multi-provider-panel,
  .provider-editor,
  .preset-meta { gap: 12px; }

  .field-grid { grid-template-columns: 1fr; gap: 10px; }
  .field { gap: 6px; }
  .field span { font-size: 0.85rem; }
  .field input, .field select { padding: 10px 12px; font-size: 0.92rem; }

  .voice-slot { padding: 10px 12px; }
  .voice-slot-name { font-size: 0.72rem; }

  .provider-meta { padding: 10px 12px; gap: 4px; font-size: 0.85rem; }
  .voice-list, .provider-tabs, .form-actions { gap: 8px; }
  .voice-option { padding: 3px; }
  .voice-chip { padding: 6px 10px; font-size: 0.85rem; }
  .preview-btn { width: 30px; height: 30px; }
  .preview-btn svg { width: 14px; height: 14px; }
  .mini-btn { padding: 5px 7px; font-size: 0.72rem; }

  .preset-grid {
    grid-template-columns: 1fr;
    margin-bottom: 14px;
  }
  .preset-card { padding: 14px; border-radius: 12px; }

  .feedback { padding: 10px 12px; font-size: 0.85rem; }
  .form-actions {
    flex-direction: column-reverse;
    align-items: stretch;
  }
  .secondary-btn,
  .primary-btn {
    width: 100%;
    padding: 11px 14px;
    font-size: 0.92rem;
  }
}
</style>
