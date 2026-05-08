# EngLearning.Api

ASP.NET backend for an English-learning app with:

- user registration and login
- MySQL storage
- multiple word libraries imported from JSON files
- random word drawing with duplicate exclusion per user
- AI-assisted word selection through an OpenAI-compatible API such as DeepSeek
- short article generation, dialogue generation, or both together
- AI reading comprehension generation and AI cloze generation
- AI grading and explanation for reading/cloze practice submissions
- Chinese translation and sentence-pattern analysis for each generated output
- daily study statistics
- speech generation for article reading or custom text
- daily vocabulary exam

Detailed API documentation: `API_DOCUMENTATION.md`

## Run

1. Update `appsettings.json` or environment variables for MySQL, default AI provider options, and speech provider settings.
2. Put all word-bank JSON files into the `wordbanks` folder. Nested subfolders are supported.
3. Start MySQL and create the target database.
4. Run:

```powershell
dotnet run
```

The app auto-creates tables on startup and can auto-import the JSON files from the configured word-bank folder.
If MySQL is temporarily unavailable, the API now stays online, `/health` returns `503` with the latest database error, and `/api/*` endpoints return `503` until the database becomes reachable.
Swagger UI is available at `http://localhost:5000/swagger` or the active ASP.NET launch URL plus `/swagger`.

## Word-bank import folder

Default configuration:

```json
"WordBankImport": {
  "DirectoryPath": "wordbanks",
  "AutoImportOnStartup": true,
  "Recursive": true
}
```

- `DirectoryPath` is the root folder for word-bank JSON files
- `Recursive=true` means subfolders are imported automatically
- each JSON file is imported as one library
- the system identifies imported libraries by relative file path, so different subfolders will not overwrite each other by mistake

## SQL import script

If you want to rebuild libraries directly through SQL instead of runtime JSON import:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\generate-wordbank-import-sql.ps1 `
  -SourceDirectory .\wordbanks `
  -OutputFile .\scripts\import-wordbanks.sql `
  -Recursive $true
```

The generated SQL file will:

- delete existing data from `word_libraries`
- recreate all libraries from the specified word-bank folder
- insert all words into `words`

## Swagger auth

Most APIs require a bearer token.

1. Call `POST /api/auth/login` or `POST /api/auth/register`
2. Copy the returned `token`
3. In Swagger UI click `Authorize`
4. Enter `Bearer your-token`

## Main APIs

- `POST /api/auth/register`
- `POST /api/auth/login`
- `POST /api/auth/logout`
- `GET /api/auth/me`
- `GET /api/ai/settings`
- `PUT /api/ai/settings`
- `GET /api/libraries`
- `POST /api/libraries/import`
- `POST /api/libraries/{libraryId}/draw`
- `POST /api/libraries/{libraryId}/ai-select`
- `GET /api/words/drawn`
- `POST /api/articles/generate`
- `GET /api/articles`
- `GET /api/articles/{articleId}`
- `GET /api/stats/daily`
- `POST /api/audio/speech`
- `GET /api/audio/speech/{audioId}`
- `POST /api/exams/daily`
- `GET /api/exams/today`
- `GET /api/exams/{examId}`
- `POST /api/exams/{examId}/submit`
- `POST /api/practices/generate`
- `GET /api/practices`
- `GET /api/practices/{practiceId}`
- `POST /api/practices/{practiceId}/submit`

## Article output

Generated article responses now include:

- `title`
- `outputMode`
- `genre`
- `difficultyLevel`
- `article`
- `dialogue`

`article` and `dialogue` are returned independently. You can generate:

- article only
- dialogue only
- both article and dialogue

Each generated block contains:

- `content`
- `translation`
- `sentenceAnalyses`

Each `sentenceAnalyses` item contains:

- `sentence`
- `translation`
- `pattern`
- `analysis`

`POST /api/articles/generate` accepts these core fields:

- `wordIds`
- `topic`
- `genre`
- `outputMode` = `article` / `dialogue` / `both`
- `difficultyLevel` = `1` / `2` / `3` / `4`
- `paragraphs`

`POST /api/libraries/{libraryId}/ai-select` lets AI choose suitable new words.

- AI only selects from words not yet drawn by the current user
- it also receives a recent list of already generated words for diversity
- you can pass `topic`, `genre`, `outputMode`, and `difficultyLevel`
- selected words are written into `drawn_words`, so later draws exclude them

## Speech

`POST /api/audio/speech` supports:

- article English reading via `articleId`
- article Chinese translation reading via `articleId + sourceKind=translation`
- arbitrary text reading via `text`

Response includes the generated static audio URL.

Default TTS provider configuration is now `mimo-v2.5-tts` through `POST https://api.xiaomimimo.com/v1/chat/completions`.

## Daily exam

`POST /api/exams/daily` creates or returns today's exam.

- default question count is 10
- questions are built from the user's drawn words
- each question is multiple-choice
- `POST /api/exams/{examId}/submit` returns score and per-question correctness

## AI practices

`POST /api/practices/generate` supports:

- `practiceType = reading` for reading comprehension
- `practiceType = cloze` for cloze training
- AI-generated passage, Chinese translation, questions, and per-question explanations
- `POST /api/practices/{practiceId}/submit` for scoring, detailed answers, and AI review summary
- every generated practice is stored in MySQL and can be queried through `GET /api/practices`

Practice generation also prefers realistic learning topics by default:

- social issues and public life
- biographies
- science and technology development
- education, culture, health, and other fact-based themes

Daily stats now also include generated/completed practice counts.

## AI provider config

Article generation and AI word selection now support both a server-managed official default AI and each user's own OpenAI-compatible settings stored in MySQL.

- save per-user settings through `PUT /api/ai/settings`
- read current settings plus built-in presets through `GET /api/ai/settings`
- the API key is stored encrypted in the database
- `appsettings.json` `OpenAI` section is the default first personal AI provider for users who have not saved AI settings yet
- `appsettings.json` `OpenAIOfficialDefault` is the shared official default AI used when the user has not saved a personal API key
- runtime priority is: personal API key > `OpenAIOfficialDefault` > `OpenAI`
- users can save multiple personal AI providers and switch the active provider through `selectedProviderId`

For DeepSeek:

```json
"OpenAI": {
  "ApiKey": "",
  "Model": "deepseek-chat",
  "BaseUrl": "https://api.deepseek.com",
  "ApiFormat": "ChatCompletions",
  "EndpointPath": ""
}
```

For the shared official default AI:

```json
"OpenAIOfficialDefault": {
  "ApiKey": "server-managed-key",
  "Model": "your-default-model",
  "BaseUrl": "https://your-default-provider",
  "ApiFormat": "ChatCompletions",
  "EndpointPath": "",
  "MaxTokens": 1200,
  "Temperature": 0.7,
  "UseJsonResponseFormat": false
}
```

`GET /api/ai/settings` now returns:

- `userSettings`: the current user's own saved configuration
- `effectiveSettings`: the AI configuration that the backend will really use right now
- `presets`: built-in presets such as `official-default`

If the user has saved a personal API key, that personal configuration is used.
If the user has not saved AI settings yet, the first personal provider returned by `GET /api/ai/settings` is initialized from the `OpenAI` section, including its API key when configured. If the selected personal provider has no key, the backend falls back to the shared `OpenAIOfficialDefault` configuration.

Example request:

```json
{
  "apiKey": "your-user-key",
  "baseUrl": "https://api.deepseek.com",
  "model": "deepseek-chat",
  "apiFormat": "ChatCompletions",
  "endpointPath": "",
  "maxTokens": 1200,
  "temperature": 0.7,
  "useJsonResponseFormat": false,
  "clearApiKey": false
}
```

For Mimo TTS:

```json
"Speech": {
  "ApiKey": "your_mimo_api_key",
  "BaseUrl": "https://api.xiaomimimo.com",
  "EndpointPath": "/v1/chat/completions",
  "Model": "mimo-v2.5-tts",
  "Voice": "Chloe",
  "ResponseFormat": "wav",
  "Speed": 1.0,
  "Instructions": "",
  "SupportsInstructions": true
}
```
