export type OutputMode = 'article' | 'dialogue' | 'both'
export type ArticleLength = 'short' | 'medium' | 'long' | 'extra_long'

export interface UserProfile {
  id: number
  username: string
  displayName?: string | null
}

export interface AuthResponse {
  accessTokenExpiresAt: string
  refreshTokenExpiresAt: string
  user: UserProfile
}

export interface Library {
  id: number
  name: string
  sourceFile: string
  totalWords: number
  learnedWords: number
  remainingWords: number
  createdAt: string
  isAggregate: boolean
}

export interface DrawnWord {
  id: number
  libraryId: number
  english: string
  chinese: string
  position: number
  drawnAt?: string | null
  exampleSentence?: string | null
  exampleTranslation?: string | null
  difficultyLevel?: number | null
  difficultyName?: string | null
}

export interface DrawWordsResponse {
  libraryId: number
  libraryName: string
  words: DrawnWord[]
  remainingWords: number
}

export interface AiSelectWordsResponse {
  libraryId: number
  libraryName: string
  outputMode: OutputMode
  topic?: string | null
  genre?: string | null
  level: string
  difficultyLevel: number
  words: DrawnWord[]
  remainingWords: number
  selectionReason?: string | null
  openAiResponseId?: string | null
}

export interface DrawnWordsResponse {
  words: DrawnWord[]
}

export interface LibraryWord {
  id: number
  libraryId: number
  english: string
  chinese: string
  position: number
  difficultyLevel?: number | null
  difficultyName?: string | null
}

export interface LibraryWordsResponse {
  libraryId: number
  words: LibraryWord[]
  total: number
  offset: number
  limit: number
  hasMore: boolean
  nextOffset?: number | null
}

export interface WordTestWord {
  id: number
  libraryId: number
  english: string
  chinese: string
  position: number
  drawnAt: string
  errorCount: number
}

export interface WordTestWordsResponse {
  words: WordTestWord[]
}

export interface WordTestSubmitResponse {
  sessionId: number
  totalWords: number
  incorrectWords: number
  score: number
  completedAt: string
}

export interface PersonalWord {
  id: number
  libraryId: number
  libraryName: string
  english: string
  chinese: string
  position: number
  drawnAt: string
  errorCount: number
  lastWrongAt?: string | null
}

export interface PersonalWordsResponse {
  words: PersonalWord[]
}

export interface SentenceAnalysis {
  sentence: string
  translation: string
  pattern: string
  analysis: string
}

export interface GeneratedContent {
  content: string
  translation: string
  sentenceAnalyses: SentenceAnalysis[]
}

export interface ArticleSummary {
  id: number
  title: string
  topic?: string | null
  level: string
  difficultyLevel: number
  length: ArticleLength
  outputMode: OutputMode
  genre?: string | null
  createdAt: string
}

export interface ArticleDetail {
  id: number
  title: string
  outputMode: OutputMode
  topic?: string | null
  genre?: string | null
  level: string
  difficultyLevel: number
  length: ArticleLength
  article?: GeneratedContent | null
  dialogue?: GeneratedContent | null
  openAiResponseId?: string | null
  words: DrawnWord[]
  createdAt: string
}

export interface GeneratedArticleItem {
  index: number
  articleId: number
  title: string
  outputMode: OutputMode
  topic?: string | null
  genre?: string | null
  level: string
  difficultyLevel: number
  length: ArticleLength
  article?: GeneratedContent | null
  dialogue?: GeneratedContent | null
  words: DrawnWord[]
  openAiResponseId?: string | null
  createdAt: string
}

export interface GenerateArticleResponse {
  articleId: number
  title: string
  outputMode: OutputMode
  topic?: string | null
  genre?: string | null
  level: string
  difficultyLevel: number
  length: ArticleLength
  article?: GeneratedContent | null
  dialogue?: GeneratedContent | null
  words: DrawnWord[]
  openAiResponseId?: string | null
  createdAt: string
  items: GeneratedArticleItem[]
}

export interface SpeechResponse {
  id: number
  sourceKind: string
  articleId?: number | null
  providerId: string
  voice: string
  model: string
  responseFormat: string
  speed: number
  textLength: number
  url: string
  contentType: string
  createdAt: string
  cached: boolean
}

export interface ListeningQuestion {
  id: number
  orderIndex: number
  questionType: string
  prompt: string
  options: ExamOption[]
  correctIndex: number
  correctAnswer: string
  explanation: string
}

export interface ListeningQuestionResult {
  questionId: number
  orderIndex: number
  questionType: string
  prompt: string
  options: ExamOption[]
  correctIndex: number
  selectedIndex?: number | null
  isCorrect: boolean
  correctAnswer: string
  explanation: string
}

export interface ListeningPracticeSummary {
  listeningId: number
  title: string
  contentType: 'article' | 'dialogue'
  topic?: string | null
  genre?: string | null
  materialLevel: string
  materialDifficultyLevel: number
  questionLevel: string
  questionDifficultyLevel: number
  status: string
  questionCount: number
  score?: number | null
  correctCount?: number | null
  audioUrl: string
  createdAt: string
  submittedAt?: string | null
}

export interface ListeningPractice {
  listeningId: number
  title: string
  contentType: 'article' | 'dialogue'
  topic?: string | null
  genre?: string | null
  materialLevel: string
  materialDifficultyLevel: number
  questionLevel: string
  questionDifficultyLevel: number
  content: string
  translation: string
  status: string
  questionCount: number
  score?: number | null
  correctCount?: number | null
  audioId: number
  audioUrl: string
  audioContentType: string
  audioCached: boolean
  createdAt: string
  submittedAt?: string | null
  questions: ListeningQuestion[]
  results?: ListeningQuestionResult[]
}

export interface WritingError {
  orderIndex: number
  errorType: string
  original: string
  correction: string
  explanation: string
}

export interface WritingPracticeSummary {
  writingId: number
  title: string
  topic?: string | null
  genre?: string | null
  level: string
  difficultyLevel: number
  wordCount: number
  status: string
  score?: number | null
  createdAt: string
  submittedAt?: string | null
}

export interface WritingPractice {
  writingId: number
  title: string
  topic?: string | null
  genre?: string | null
  level: string
  difficultyLevel: number
  wordCount: number
  prompt: string
  requirements: string
  sampleEssay: string
  sampleTranslation: string
  sampleAnalysis: string
  status: string
  userEssay?: string | null
  submittedSampleEssay?: string | null
  submittedSampleTranslation?: string | null
  viewedSampleEssay: boolean
  usedOtherReference: boolean
  referenceNote?: string | null
  score?: number | null
  overallFeedback?: string | null
  correctedEssay?: string | null
  errors: WritingError[]
  createdAt: string
  submittedAt?: string | null
}

export interface SpeechVoiceOption {
  id: string
  name: string
  gender: string
  previewUrl: string
}

export interface SpeechProviderOption {
  id: string
  name: string
  description: string
  isAvailable: boolean
  model: string
  responseFormat: string
  defaultVoice: string
  defaultMaleVoice: string
  defaultFemaleVoice: string
  defaultSpeed: number
  voices: SpeechVoiceOption[]
}

export interface UserSpeechSettings {
  providerId: string
  voice: string
  maleVoice: string
  femaleVoice: string
  speed: number
  updatedAt?: string | null
}

export interface EffectiveSpeechSettings {
  isAvailable: boolean
  providerId: string
  providerName: string
  voice: string
  maleVoice: string
  femaleVoice: string
  model: string
  responseFormat: string
  speed: number
}

export interface SpeechSettingsCatalogResponse {
  userSettings: UserSpeechSettings
  effectiveSettings: EffectiveSpeechSettings
  providers: SpeechProviderOption[]
}

export interface SaveUserSpeechSettingsRequest {
  providerId: string
  voice?: string | null
  maleVoice?: string | null
  femaleVoice?: string | null
  speed?: number | null
}

export interface AiSettingsPreset {
  id: string
  name: string
  description: string
  isAvailable: boolean
  usesServerManagedApiKey: boolean
  baseUrl: string
  model: string
  apiFormat: string
  endpointPath: string
  maxTokens: number
  temperature: number
  useJsonResponseFormat: boolean
  timeoutSeconds: number
}

export interface UserAiSettings {
  hasUserApiKey: boolean
  maskedApiKey?: string | null
  baseUrl: string
  model: string
  apiFormat: string
  endpointPath: string
  maxTokens: number
  temperature: number
  useJsonResponseFormat: boolean
  timeoutSeconds: number
  updatedAt?: string | null
  selectedProviderId?: string | null
  providers: UserAiProvider[]
}

export interface UserAiProvider {
  id: string
  name: string
  hasApiKey: boolean
  maskedApiKey?: string | null
  baseUrl: string
  model: string
  apiFormat: string
  endpointPath: string
  maxTokens: number
  temperature: number
  useJsonResponseFormat: boolean
  timeoutSeconds: number
}

export interface EffectiveAiSettings {
  isAvailable: boolean
  sourceId: string
  sourceName: string
  usesServerManagedApiKey: boolean
  baseUrl: string
  model: string
  apiFormat: string
  endpointPath: string
  maxTokens: number
  temperature: number
  useJsonResponseFormat: boolean
  timeoutSeconds: number
}

export interface AiSettingsCatalogResponse {
  userSettings: UserAiSettings
  effectiveSettings: EffectiveAiSettings
  presets: AiSettingsPreset[]
}

export interface TestAiModelRequest {
  source: string
}

export interface TestAiModelResponse {
  source: string
  sourceName: string
  success: boolean
  baseUrl: string
  model: string
  apiFormat: string
  endpointPath: string
  timeoutSeconds: number
  elapsedMilliseconds: number
  responseId?: string | null
  output?: string | null
  error?: string | null
}

export interface SaveUserAiSettingsRequest {
  apiKey?: string | null
  baseUrl: string
  model: string
  apiFormat: string
  endpointPath: string
  maxTokens: number
  temperature: number
  useJsonResponseFormat: boolean
  timeoutSeconds: number
  clearApiKey: boolean
  selectedProviderId?: string | null
  providers?: SaveUserAiProviderRequest[]
}

export interface SaveUserAiProviderRequest {
  id?: string | null
  name?: string | null
  apiKey?: string | null
  baseUrl?: string | null
  model?: string | null
  apiFormat?: string | null
  endpointPath?: string | null
  maxTokens?: number | null
  temperature?: number | null
  useJsonResponseFormat?: boolean | null
  timeoutSeconds?: number | null
  clearApiKey: boolean
}

export type GenerationJobStatus = 'queued' | 'running' | 'succeeded' | 'failed'

export type GenerationJobType =
  | 'article_preview'
  | 'ai_practice'
  | 'listening_practice'
  | 'writing_practice'
  | 'speech_audio'
  | 'word_ai_select'
  | 'ai_model_test'
  | 'ai_practice_review'
  | 'writing_evaluation'

export interface GenerationJobSummary {
  jobId: number
  jobType: GenerationJobType | string
  status: GenerationJobStatus | string
  title?: string | null
  modelSourceId?: string | null
  modelSourceName?: string | null
  modelName?: string | null
  resultResourceType?: string | null
  resultResourceId?: number | null
  errorMessage?: string | null
  createdAt: string
  startedAt?: string | null
  completedAt?: string | null
  durationMs?: number | null
}

export interface GenerationJobDetail extends GenerationJobSummary {
  requestPayload?: unknown
  resultPayload?: unknown
}

export interface GenerationJobAccepted {
  jobId: number
  jobType: GenerationJobType | string
  status: GenerationJobStatus | string
  title?: string | null
  createdAt: string
}

export interface DailyStudyRecord {
  day: string
  drawnWords: number
  generatedArticles: number
  generatedArticleWords: number
  completedExams: number
  averageExamScore: number
  studied: boolean
}

export interface DailyStudyStats {
  today: string
  requestedDays: number
  activeDays: number
  currentStreakDays: number
  totalDrawnWords: number
  totalArticles: number
  totalCompletedExams: number
  todayDrawnWords: number
  todayGeneratedArticles: number
  todayCompletedExams: number
  todayAverageExamScore: number
  days: DailyStudyRecord[]
}

export interface ExamOption {
  index: number
  text: string
}

export interface ExamQuestion {
  id: number
  wordId: number
  questionType: string
  prompt: string
  options: ExamOption[]
  correctIndex: number
  correctAnswer: string
  explanation: string
}

export interface ExamQuestionResult {
  questionId: number
  wordId: number
  questionType: string
  prompt: string
  options: ExamOption[]
  correctIndex: number
  selectedIndex?: number | null
  isCorrect: boolean
  correctAnswer: string
  explanation: string
}

export interface ExamState {
  examId: number
  examDay: string
  status: string
  questionCount: number
  score?: number | null
  correctCount?: number | null
  createdAt?: string
  submittedAt?: string | null
  questions: ExamQuestion[]
  results?: ExamQuestionResult[]
}

export interface AiPracticeQuestion {
  id: number
  orderIndex: number
  questionType: string
  prompt: string
  options: ExamOption[]
  correctIndex: number
  correctAnswer: string
  explanation: string
}

export interface AiPracticeQuestionResult {
  questionId: number
  orderIndex: number
  questionType: string
  prompt: string
  options: ExamOption[]
  correctIndex: number
  selectedIndex?: number | null
  isCorrect: boolean
  correctAnswer: string
  explanation: string
}

export interface AiPracticeSummary {
  practiceId: number
  practiceType: 'reading' | 'cloze'
  title: string
  topic?: string | null
  genre?: string | null
  level: string
  difficultyLevel: number
  status: string
  questionCount: number
  score?: number | null
  correctCount?: number | null
  createdAt: string
  submittedAt?: string | null
}

export interface AiPractice {
  practiceId: number
  practiceType: 'reading' | 'cloze'
  title: string
  topic?: string | null
  genre?: string | null
  level: string
  difficultyLevel: number
  passage: string
  translation: string
  status: string
  questionCount: number
  score?: number | null
  correctCount?: number | null
  reviewSummary?: string | null
  createdAt: string
  submittedAt?: string | null
  questions: AiPracticeQuestion[]
  results?: AiPracticeQuestionResult[]
}

export interface CurrentAffairsQuestion {
  id: number
  orderIndex: number
  questionType: string
  prompt: string
  options: ExamOption[]
  correctIndex: number
  correctAnswer: string
  explanation: string
}

export interface CurrentAffairsQuestionResult {
  questionId: number
  orderIndex: number
  questionType: string
  prompt: string
  options: ExamOption[]
  correctIndex: number
  selectedIndex?: number | null
  isCorrect: boolean
  correctAnswer: string
  explanation: string
}

export interface CurrentAffairsReading {
  id: number
  day: string
  title: string
  topic: string
  genre: string
  level: string
  difficultyLevel: number
  passage: string
  translation: string
  generatedAt: string
  headlines: string[]
  questions: CurrentAffairsQuestion[]
}

export interface CurrentAffairsSubmitResult {
  id: number
  day: string
  title: string
  questionCount: number
  correctCount: number
  score: number
  results: CurrentAffairsQuestionResult[]
}
