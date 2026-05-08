# EngLearning API 接口文档

## 1. 概览

后端技术栈：

- `ASP.NET Core Minimal API`
- `MySQL`
- `Swagger / OpenAPI`
- `OpenAI 兼容接口`，支持 DeepSeek、OpenAI 官方、其他兼容服务
- `Mimo TTS` 语音合成

当前后端能力：

- 用户注册、登录、登出、会话鉴权
- 多词库导入、查询
- 按词库抽词，且已抽过单词自动去重
- AI 选词
- AI 生成短文、对话、短文+对话
- 生成英文正文、中文翻译、句型分析
- AI 生成阅读理解训练
- AI 生成完形填空训练
- 提交阅读/完形后自动评分，并返回逐题讲解和 AI 总结
- 记录每次阅读理解、完形填空训练，并支持历史查询
- 文章/对话语音朗读
- 每日单词考试
- 每日学习统计

默认生成内容偏好：

- 社会热点与公共议题
- 真实信息与事实性内容
- 人物传记
- 科学发展、技术进步
- 教育、文化、健康等现实主题

说明：

- 除登录、注册、首页、健康检查外，其余接口都需要 `Bearer Token`
- 所有 JSON 返回字段均为 `camelCase`
- Swagger 地址：`/swagger`
- OpenAPI JSON：`/swagger/v1/swagger.json`

---

## 2. 鉴权

请求头：

```http
Authorization: Bearer {token}
```

未登录时返回：

```json
{
  "message": "Unauthorized.",
  "status": 401
}
```

---

## 3. 系统接口

### `GET /`

获取系统概览。

### `GET /health`

获取服务和数据库健康状态。

---

## 4. 用户接口

### `POST /api/auth/register`

注册并返回登录态。

请求体：

```json
{
  "username": "alice",
  "password": "123456",
  "displayName": "Alice"
}
```

### `POST /api/auth/login`

登录并返回 `token`。

请求体：

```json
{
  "username": "alice",
  "password": "123456"
}
```

### `POST /api/auth/logout`

退出当前登录会话。

### `GET /api/auth/me`

获取当前用户信息。

---

## 5. AI 配置接口

用于保存“当前用户自己的 OpenAI 兼容配置”，而不是写死在配置文件里。

数据库表：`user_openai_settings`

### `GET /api/ai/settings`

获取当前用户 AI 配置和预设列表。

### `PUT /api/ai/settings`

保存当前用户 AI 配置。

请求体：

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

字段说明：

- `apiKey`：用户自己的 API Key
- `baseUrl`：兼容接口根地址
- `model`：模型名
- `apiFormat`：`Responses` 或 `ChatCompletions`
- `endpointPath`：可留空，留空后按 `apiFormat` 自动选默认路径
- `maxTokens`：输出上限，服务端会限制在 `200-25600`
- `temperature`：范围 `0-2`
- `useJsonResponseFormat`：是否请求 JSON 格式输出
- `clearApiKey`：是否清空已保存密钥

---

## 6. 词库接口

### `GET /api/libraries`

获取词库列表。

返回每个词库的：

- `id`
- `name`
- `sourceFile`
- `totalWords`
- `learnedWords`
- `remainingWords`
- `createdAt`

### `POST /api/libraries/import`

从词库目录导入词库。

请求体：

```json
{
  "directoryPath": "C:\\wordbanks",
  "replaceExisting": false
}
```

### `POST /api/libraries/{libraryId}/draw`

从指定词库中随机抽词。

请求体：

```json
{
  "count": 20
}
```

规则：

- 仅抽取当前用户尚未抽过的单词
- 抽出的单词会写入 `drawn_words`
- 下次继续自动排除

### `POST /api/libraries/{libraryId}/ai-select`

让 AI 从候选词中选词。

请求体：

```json
{
  "count": 15,
  "topic": "science education",
  "genre": "biography",
  "outputMode": "article",
  "difficultyLevel": 2,
  "candidatePoolSize": 120
}
```

说明：

- 只会从该词库当前“未抽取”的词里选
- AI 同时会参考该用户已经用过的单词，尽量减少重复
- 可配合 `topic`、`genre`、`outputMode`、`difficultyLevel`

### `GET /api/words/drawn`

查询当前用户已经抽取过的单词。

查询参数：

- `libraryId`：可选
- `limit`：可选，默认 `100`

---

## 7. 文章 / 对话接口

数据库表：

- `articles`
- `article_words`

### `POST /api/articles/generate`

用已抽取单词生成短文、对话或两者同时生成。

请求体：

```json
{
  "wordIds": [101, 102, 103],
  "topic": "science museum",
  "level": "Intermediate",
  "paragraphs": 3,
  "outputMode": "both",
  "genre": "real-world educational story",
  "difficultyLevel": 3
}
```

字段说明：

- `wordIds`：必填，只能使用当前用户已抽取的单词
- `topic`：主题
- `level`：可选文本级别描述
- `paragraphs`：段落数建议
- `outputMode`：`article` / `dialogue` / `both`
- `genre`：题材
- `difficultyLevel`：`1-4`

返回核心字段：

- `articleId`
- `title`
- `outputMode`
- `topic`
- `genre`
- `level`
- `difficultyLevel`
- `article`
- `dialogue`
- `words`
- `openAiResponseId`
- `createdAt`

其中 `article` / `dialogue` 结构：

```json
{
  "content": "English content",
  "translation": "中文翻译",
  "sentenceAnalyses": [
    {
      "sentence": "Key sentence",
      "translation": "句子翻译",
      "pattern": "Grammar pattern",
      "analysis": "中文句型分析"
    }
  ]
}
```

### `GET /api/articles`

获取文章/对话历史列表。

### `GET /api/articles/{articleId}`

获取文章/对话详情。

---

## 8. 阅读理解 / 完形填空接口

数据库表：

- `ai_practices`
- `ai_practice_questions`

### `POST /api/practices/generate`

生成 AI 训练题。

请求体：

```json
{
  "practiceType": "reading",
  "topic": "scientific development",
  "genre": "real-world article",
  "difficultyLevel": 2,
  "questionCount": 5
}
```

字段说明：

- `practiceType`：`reading` 或 `cloze`
- `topic`：主题，可空
- `genre`：题材，可空
- `difficultyLevel`：`1-4`
- `questionCount`：题目数，服务端限制 `3-10`

生成结果包含：

- 英文原文 `passage`
- 中文翻译 `translation`
- 题目列表 `questions`
- 每题选项
- 每题标准答案索引
- 每题讲解（服务端保存，提交后返回）

返回示例：

```json
{
  "practiceId": 12,
  "practiceType": "reading",
  "title": "A Scientist and Her Community",
  "topic": "scientific development",
  "genre": "real-world article",
  "level": "Level 2 - Elementary",
  "difficultyLevel": 2,
  "passage": "....",
  "translation": "....",
  "status": "draft",
  "questionCount": 5,
  "score": null,
  "correctCount": null,
  "reviewSummary": null,
  "createdAt": "2026-05-05T09:00:00+00:00",
  "submittedAt": null,
  "questions": [
    {
      "id": 101,
      "orderIndex": 1,
      "questionType": "detail",
      "prompt": "What does the writer say about ...?",
      "options": [
        { "index": 0, "text": "..." },
        { "index": 1, "text": "..." },
        { "index": 2, "text": "..." },
        { "index": 3, "text": "..." }
      ]
    }
  ]
}
```

说明：

- 每次生成一套阅读理解或完形填空，都会写入 MySQL
- 记录主表为 `ai_practices`
- 题目明细表为 `ai_practice_questions`
- 不会覆盖之前的训练记录

### `GET /api/practices`

获取阅读理解 / 完形填空历史记录列表。

查询参数：

- `practiceType`：可选，`reading` / `cloze`
- `status`：可选，`draft` / `submitted`
- `limit`：可选，默认 `50`，最大 `200`

返回示例：

```json
[
  {
    "practiceId": 12,
    "practiceType": "reading",
    "title": "A Scientist and Her Community",
    "topic": "scientific development",
    "genre": "real-world article",
    "level": "Level 2 - Elementary",
    "difficultyLevel": 2,
    "status": "submitted",
    "questionCount": 5,
    "score": 80,
    "correctCount": 4,
    "createdAt": "2026-05-05T09:00:00+00:00",
    "submittedAt": "2026-05-05T09:08:00+00:00"
  }
]
```

### `GET /api/practices/{practiceId}`

获取某次训练详情。

### `POST /api/practices/{practiceId}/submit`

提交训练答案，自动评分，并返回：

- 总分 `score`
- 正确题数 `correctCount`
- 每题对错
- 正确答案
- 每题讲解
- AI 总结讲评 `reviewSummary`

请求体：

```json
{
  "answers": [
    {
      "questionId": 101,
      "selectedIndex": 2
    }
  ]
}
```

返回结果中的 `results` 每题包含：

- `questionId`
- `orderIndex`
- `questionType`
- `prompt`
- `options`
- `correctIndex`
- `selectedIndex`
- `isCorrect`
- `correctAnswer`
- `explanation`

---

## 9. 语音接口

数据库表：`generated_audio`

默认 TTS：

- 模型：`mimo-v2.5-tts`
- 接口：`POST https://api.xiaomimimo.com/v1/chat/completions`

### `POST /api/audio/speech`

生成语音，支持三种来源：

- 文章英文正文
- 文章中文翻译
- 自定义文本

请求体示例 1：文章英文朗读

```json
{
  "articleId": 12,
  "sourceKind": "content",
  "voice": "alloy",
  "responseFormat": "mp3",
  "speed": 1.0
}
```

请求体示例 2：自定义文本朗读

```json
{
  "text": "Hello, welcome to English study.",
  "voice": "alloy",
  "responseFormat": "mp3",
  "speed": 1.0
}
```

### `GET /api/audio/speech/{audioId}`

获取已生成语音信息。

---

## 10. 每日考试接口

数据库表：

- `daily_exams`
- `daily_exam_questions`

### `POST /api/exams/daily`

创建或返回当天考试。

请求体：

```json
{
  "questionCount": 10,
  "timezoneOffsetMinutes": 480,
  "libraryId": 1
}
```

规则：

- 同一用户每天只有一份考试
- 出题基于已抽取单词
- 默认题型为四选一

### `GET /api/exams/today`

获取今天的考试。

### `GET /api/exams/{examId}`

获取指定考试详情。

### `POST /api/exams/{examId}/submit`

提交考试答案并评分。

请求体：

```json
{
  "answers": [
    {
      "questionId": 20,
      "selectedIndex": 1
    }
  ]
}
```

---

## 11. 学习统计接口

### `GET /api/stats/daily`

获取每日学习情况。

查询参数：

- `days`：统计天数，默认 `30`
- `timezoneOffsetMinutes`：默认 `480`

当前统计已包含：

- 抽词数
- 生成文章数
- 文章使用单词数
- 生成练习数
- 完成练习数
- 练习平均分
- 完成考试数
- 考试平均分
- 连续学习天数

返回核心字段：

- `today`
- `requestedDays`
- `activeDays`
- `currentStreakDays`
- `totalDrawnWords`
- `totalArticles`
- `totalCompletedPractices`
- `totalCompletedExams`
- `todayDrawnWords`
- `todayGeneratedArticles`
- `todayGeneratedPractices`
- `todayCompletedPractices`
- `todayAveragePracticeScore`
- `todayCompletedExams`
- `todayAverageExamScore`
- `days`

`days` 中每一项包含：

- `day`
- `drawnWords`
- `generatedArticles`
- `generatedArticleWords`
- `generatedPractices`
- `completedPractices`
- `averagePracticeScore`
- `completedExams`
- `averageExamScore`
- `studied`

---

## 12. 主要错误码

- `400`：参数错误
- `401`：未登录或 Token 无效
- `404`：资源不存在
- `409`：业务冲突，例如重复提交、可用单词不足
- `500`：服务端错误
- `502`：上游 AI / TTS 服务错误
- `503`：数据库尚未就绪

---

## 13. 推荐前端调用顺序

### 学单词 + 生成文章

1. `POST /api/auth/login`
2. `GET /api/libraries`
3. `POST /api/libraries/{libraryId}/draw` 或 `POST /api/libraries/{libraryId}/ai-select`
4. `GET /api/words/drawn`
5. `POST /api/articles/generate`
6. `POST /api/audio/speech`

### 阅读 / 完形训练

1. `POST /api/practices/generate`
2. 展示 `passage`、`translation`、`questions`
3. 用户答题
4. `POST /api/practices/{practiceId}/submit`
5. 展示逐题讲解和 `reviewSummary`

### 每日考试

1. `POST /api/exams/daily`
2. 用户答题
3. `POST /api/exams/{examId}/submit`
4. `GET /api/stats/daily`

---

## 14. Swagger 使用

1. 启动后打开 `http://localhost:{port}/swagger`
2. 调用登录或注册接口拿到 `token`
3. 点击右上角 `Authorize`
4. 输入：

```text
Bearer 你的token
```

即可直接调试受保护接口。
