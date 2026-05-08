# 前端接入文档：TTS 语速

更新时间：2026-05-06

这份文档给前端同学，说明当前后端已经支持 TTS 语速的保存和使用，前端需要如何接入。

## 1. 当前状态

后端已经支持两层语速控制：

1. 用户默认语速：保存在 `/api/audio/settings`
2. 单次生成覆盖语速：调用 `/api/audio/speech` 时通过 `speed` 传入

实际回归已经通过：

- `GET /api/audio/settings` 会返回 `speed`
- `PUT /api/audio/settings` 可以保存 `speed`
- `POST /api/audio/speech` 不传 `speed` 时，会使用用户已保存的默认语速
- `POST /api/audio/speech` 传 `speed` 时，会覆盖用户默认语速，仅对本次生成生效

## 2. 语速规则

- 取值范围：`0.25` 到 `4.0`
- 后端会自动裁剪到这个范围
- 后端会保留两位小数
- 默认值：当前 provider 默认是 `1.0`

建议前端控件：

- 使用 slider 或 number input
- 步长建议 `0.05` 或 `0.1`
- UI 默认显示 `1.0`

## 3. 接口变更

### 3.1 获取语音设置

`GET /api/audio/settings`

请求头：

```http
Authorization: Bearer <token>
```

返回示例：

```json
{
  "userSettings": {
    "providerId": "qwen-local",
    "voice": "vivian",
    "speed": 1.35,
    "updatedAt": "2026-05-06T10:20:20.9417234+00:00"
  },
  "effectiveSettings": {
    "isAvailable": true,
    "providerId": "qwen-local",
    "providerName": "Qwen TTS",
    "voice": "vivian",
    "model": "qwen-tts",
    "responseFormat": "wav",
    "speed": 1.35
  },
  "providers": [
    {
      "id": "qwen-local",
      "name": "Qwen TTS",
      "description": "本地 qwen-tts 服务",
      "isAvailable": true,
      "model": "qwen-tts",
      "responseFormat": "wav",
      "defaultVoice": "vivian",
      "defaultSpeed": 1.0,
      "voices": [
        {
          "id": "vivian",
          "name": "Vivian / 十三"
        }
      ]
    }
  ]
}
```

### 3.2 保存语音设置

`PUT /api/audio/settings`

请求体：

```json
{
  "providerId": "qwen-local",
  "voice": "vivian",
  "speed": 1.35
}
```

说明：

- `speed` 可传小数
- 如果前端不传 `speed`，后端会回退到已有用户设置或 provider 默认值
- 建议前端保存时始终显式传 `speed`

### 3.3 生成语音

`POST /api/audio/speech`

请求体示例 1：使用用户默认语速

```json
{
  "text": "Backend saved speed verification.",
  "sourceKind": "custom"
}
```

请求体示例 2：本次覆盖语速

```json
{
  "text": "Backend override speed verification.",
  "sourceKind": "custom",
  "speed": 0.8
}
```

返回示例：

```json
{
  "id": 32,
  "sourceKind": "text",
  "articleId": null,
  "providerId": "qwen-local",
  "voice": "vivian",
  "model": "qwen-tts",
  "responseFormat": "wav",
  "speed": 0.8,
  "textLength": 36,
  "url": "/audio/qwen-local/vivian/20260506/49c73b2e03b44655aa7631044da42de9.wav",
  "contentType": "audio/wav",
  "createdAt": "2026-05-06T10:20:27.3831636+00:00",
  "cached": false
}
```

## 4. 前端类型需要更新

当前前端 `SpeechResponse.speed` 已经存在，不需要改。

需要改的是设置相关类型，文件：

- `eng-learning-web/src/types/api.ts`

### 4.1 `SpeechProviderOption`

现在前端缺少 `defaultSpeed`

应改成：

```ts
export interface SpeechProviderOption {
  id: string
  name: string
  description: string
  isAvailable: boolean
  model: string
  responseFormat: string
  defaultVoice: string
  defaultSpeed: number
  voices: SpeechVoiceOption[]
}
```

### 4.2 `UserSpeechSettings`

现在前端缺少 `speed`

应改成：

```ts
export interface UserSpeechSettings {
  providerId: string
  voice: string
  speed: number
  updatedAt?: string | null
}
```

### 4.3 `EffectiveSpeechSettings`

现在前端缺少 `speed`

应改成：

```ts
export interface EffectiveSpeechSettings {
  isAvailable: boolean
  providerId: string
  providerName: string
  voice: string
  model: string
  responseFormat: string
  speed: number
}
```

### 4.4 `SaveUserSpeechSettingsRequest`

现在前端缺少 `speed`

应改成：

```ts
export interface SaveUserSpeechSettingsRequest {
  providerId: string
  voice?: string | null
  speed?: number | null
}
```

## 5. 前端建议改动点

## 5.1 设置页

页面：

- `eng-learning-web/src/views/AiSettings.vue`

建议：

1. 在 TTS provider / voice 下面增加语速控件
2. 页面初始化时从 `speechCatalog.userSettings.speed` 回填
3. provider 切换时，如果是首次进入该页，可以默认带出 `selectedSpeechProvider.defaultSpeed`
4. 保存时调用 `PUT /api/audio/settings`，把 `speed` 一起提交

建议表单字段：

```ts
const speechForm = reactive({
  providerId: '',
  voice: '',
  speed: 1.0
})
```

## 5.2 学习页 / 文章播放

页面：

- `eng-learning-web/src/views/Study.vue`

当前问题：

- 现在 `playAudio()` 和 `playSentenceAudio()` 没有传 `speed`
- 因为后端已经支持用户默认语速，所以即使前端不改，这两个入口也会吃到保存后的默认语速

建议：

1. 如果只做“全局默认语速”，这里可以先不传 `speed`
2. 如果要做“播放器临时调速”，就在调用 `/api/audio/speech` 时额外传 `speed`

例如：

```ts
const payload = {
  articleId: currentArticle.value.id,
  sourceKind: activeTab.value === 'article' ? 'content' : 'dialogue',
  speed: localPlaybackSpeed.value
}
```

## 5.3 听力页

页面：

- `eng-learning-web/src/views/Listening.vue`

如果听力播放也要支持临时语速，调用 `/api/audio/speech` 时同样传 `speed`。

如果听力只需要跟随用户默认语速，也可以不传。

## 6. 推荐的前端交互方案

建议分两层：

1. 设置页保存“默认语速”
2. 播放器提供“本次播放语速”

这样行为最清楚：

- 默认语速：跨页面生效
- 本次播放语速：只影响当前一次生成

如果第一阶段想少改，先做设置页默认语速就够了。

## 7. 最小落地方案

如果这次只做最小改动，建议前端先完成下面 3 项：

1. 更新 `src/types/api.ts` 的 speech settings 类型
2. 在 `AiSettings.vue` 增加 `speed` 输入和保存
3. 保持 `Study.vue` / `Listening.vue` 现有调用不变，让它们自动使用用户默认语速

这样不需要大改播放器逻辑，也已经能让用户真正调语速。

## 8. 联调检查清单

前端完成后，按下面顺序回归：

1. 打开设置页，确认能看到当前 `speed`
2. 把 `speed` 改成 `1.35` 并保存
3. 刷新设置页，确认 `speed` 仍然是 `1.35`
4. 在文章页或句子播放入口生成一次语音
5. 检查返回的 `SpeechResponse.speed` 是否为 `1.35`
6. 如果做了临时覆盖语速，再测一次 `speed=0.8`
7. 检查返回的 `SpeechResponse.speed` 是否为 `0.8`

## 9. 后端已验证的事实

后端当前已通过真实接口验证：

- 保存 `speed=1.35` 成功
- 不传 `speed` 生成时，返回 `speed=1.35`
- 传 `speed=0.8` 生成时，返回 `speed=0.8`

所以前端只要按本文档接入，不需要再改后端协议。
