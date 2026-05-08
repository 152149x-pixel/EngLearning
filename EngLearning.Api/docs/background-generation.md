# 后台生成任务前端对接文档

本文档描述后端新增的后台生成接口。旧的同步生成接口仍保留；前端需要“用户关闭页面后仍继续生成”的场景时，改用本接口。

## 认证

所有接口都需要登录后的 Bearer Token：

```http
Authorization: Bearer {token}
```

## 任务状态

`status` 取值：

- `queued`: 已入队，等待后台 worker 执行
- `running`: 正在生成
- `succeeded`: 已完成，`resultPayload` 有生成结果
- `failed`: 失败，`errorMessage` 有失败原因

`jobType` 取值：

- `article_preview`: 文章/对话预览生成，对应旧接口 `POST /api/articles/generate`
- `ai_practice`: 阅读理解/完形练习生成，对应旧接口 `POST /api/practices/generate`
- `listening_practice`: 听力材料、音频和题目生成，对应旧接口 `POST /api/listening-practices/generate`
- `writing_practice`: 写作练习生成，对应旧接口 `POST /api/writing-practices/generate`

## 提交后台任务

### 生成听力

```http
POST /api/generation-jobs/listening-practice
Content-Type: application/json
```

请求体与旧的 `POST /api/listening-practices/generate` 完全一致：

```json
{
  "contentType": "dialogue",
  "topic": "AI and campus art competitions",
  "genre": "student discussion",
  "materialDifficultyLevel": 3,
  "generateQuestions": true,
  "questionDifficultyLevel": 3,
  "questionCount": 5,
  "providerId": "mimo",
  "responseFormat": "mp3",
  "speed": 1.0
}
```

响应为 `202 Accepted`：

```json
{
  "jobId": 123,
  "jobType": "listening_practice",
  "status": "queued",
  "title": "dialogue listening: AI and campus art competitions",
  "createdAt": "2026-05-07T12:30:00Z"
}
```

### 生成阅读/完形练习

```http
POST /api/generation-jobs/ai-practice
Content-Type: application/json
```

请求体同 `POST /api/practices/generate`。

### 生成写作练习

```http
POST /api/generation-jobs/writing-practice
Content-Type: application/json
```

请求体同 `POST /api/writing-practices/generate`。

### 生成文章/对话预览

```http
POST /api/generation-jobs/article-preview
Content-Type: application/json
```

请求体同 `POST /api/articles/generate`。注意：这是预览，不会自动保存到 `articles` 表；完成后前端从 `resultPayload` 取旧接口同款预览结果，再调用现有 `POST /api/articles/save` 保存。

## 查询用户生成日志列表

```http
GET /api/generation-jobs?limit=50
```

可选过滤：

```http
GET /api/generation-jobs?jobType=listening_practice&status=succeeded&limit=20
```

响应：

```json
[
  {
    "jobId": 123,
    "jobType": "listening_practice",
    "status": "succeeded",
    "title": "dialogue listening: AI and campus art competitions",
    "resultResourceType": "listening_practice",
    "resultResourceId": 456,
    "errorMessage": null,
    "createdAt": "2026-05-07T12:30:00Z",
    "startedAt": "2026-05-07T12:30:02Z",
    "completedAt": "2026-05-07T12:31:15Z",
    "durationMs": 73000
  }
]
```

## 查询任务详情和结果

```http
GET /api/generation-jobs/{jobId}
```

任务完成后：

```json
{
  "jobId": 123,
  "jobType": "listening_practice",
  "status": "succeeded",
  "title": "dialogue listening: AI and campus art competitions",
  "resultResourceType": "listening_practice",
  "resultResourceId": 456,
  "errorMessage": null,
  "requestPayload": {
    "contentType": "dialogue",
    "topic": "AI and campus art competitions"
  },
  "resultPayload": {
    "listeningId": 456,
    "title": "AI and Campus Art",
    "contentType": "dialogue",
    "content": "Ava: ...\nNoah: ...",
    "audioUrl": "/audio/mimo/dialogue/20260507/xxx.mp3",
    "questions": []
  },
  "createdAt": "2026-05-07T12:30:00Z",
  "startedAt": "2026-05-07T12:30:02Z",
  "completedAt": "2026-05-07T12:31:15Z",
  "durationMs": 73000
}
```

失败时：

```json
{
  "jobId": 124,
  "jobType": "listening_practice",
  "status": "failed",
  "errorMessage": "AI provider request failed: 504 Gateway Timeout",
  "resultPayload": null
}
```

## 前端推荐流程

1. 用户点击生成时，调用对应 `POST /api/generation-jobs/...`。
2. 立即显示任务日志记录，状态为 `queued`。
3. 每 2-5 秒轮询 `GET /api/generation-jobs/{jobId}`，直到 `succeeded` 或 `failed`。
4. 用户关闭页面不影响后台任务；重新进入页面后调用 `GET /api/generation-jobs?limit=50` 恢复列表。
5. `succeeded` 后：
   - `listening_practice`: 可用 `resultResourceId` 跳转 `/api/listening-practices/{id}`，或直接用 `resultPayload` 渲染。
   - `ai_practice`: 可用 `resultResourceId` 跳转 `/api/practices/{id}`。
   - `writing_practice`: 可用 `resultResourceId` 跳转 `/api/writing-practices/{id}`。
   - `article_preview`: 使用 `resultPayload` 作为旧预览结果，用户确认后调用 `POST /api/articles/save`。

## 后端行为说明

- 任务写入 `generation_jobs` 表后立即返回，不等待 OpenAI 或 TTS。
- 后台 worker 在服务进程内执行任务。浏览器断开连接不会取消任务。
- 后端启动时会把 `queued` 和上次未完成的 `running` 任务重新入队。
- 任务按单 worker 顺序执行，避免多个长 OpenAI/TTS 请求同时挤占上游接口。
