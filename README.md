# EngLearning 英语学习平台

EngLearning 是一个前后端一体的英语学习 Web 应用。系统包含词库管理、单词练习、AI 例句和文章生成、阅读理解、完形填空、听力材料生成、写作批改、TTS 语音生成、学习记录和生成任务日志等功能。

项目由 ASP.NET Core 后端和 Vue 前端组成。生产环境推荐让后端统一托管前端静态文件，浏览器访问同一个地址即可使用页面和 API。

## 软件说明

### 主要功能

- 用户注册、登录、会话管理
- JSON 词库导入、词库管理、单词搜索
- 按日期抽词和测试，支持错词统计和个人词库
- AI 生成例句、短文、对话、阅读理解、完形填空、听力材料和写作题目
- 生成任务后台执行，并在页面查看任务状态和历史记录
- 阅读、听力、写作、完形填空等练习结果保存
- TTS 语音生成和音频缓存
- 支持服务端默认 AI 配置和用户个人 AI 配置
- 支持 Docker 部署和非 Docker 部署
- 支持 `eng-app` 通过 uni-app/Vue 构建安卓端资源

### 技术栈

后端：

- .NET 10
- ASP.NET Core Minimal API
- MySQL
- MySqlConnector
- Swagger / OpenAPI

前端：

- Vue 3
- Vite
- TypeScript
- Pinia
- Vue Router
- Axios
- lucide-vue-next

移动端：

- uni-app
- Vue 3
- Vite

### 目录结构

```text
.
├── EngLearning.Api/              # ASP.NET Core 后端
│   ├── Contracts/                # 请求和响应 DTO
│   ├── Data/                     # 数据库连接和初始化
│   ├── Endpoints/                # Minimal API 路由
│   ├── Models/                   # 配置模型和领域模型
│   ├── Services/                 # 业务服务
│   └── appsettings.*.example.json
├── eng-learning-web/             # 主 Vue Web 前端
├── eng-app/                      # uni-app/Vue 安卓端资源工程
├── deploy/                       # 部署文件和脚本
│   └── non-docker/               # 非 Docker 后台守护部署脚本
├── Dockerfile                    # 前后端一体 Docker 镜像构建文件
└── README.md
```

## 软件使用方法

### 本地开发环境

需要安装：

- .NET SDK 10
- Node.js 24 或兼容版本
- MySQL 8 或兼容版本

先创建数据库：

```sql
CREATE DATABASE eng_learning CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;
```

复制示例配置：

```powershell
Copy-Item .\EngLearning.Api\appsettings.example.json .\EngLearning.Api\appsettings.json
Copy-Item .\EngLearning.Api\appsettings.Development.example.json .\EngLearning.Api\appsettings.Development.json
```

修改配置中的数据库连接和 AI/TTS 配置：

- `ConnectionStrings:Default`
- `OpenAI`
- `OpenAIOfficialDefault`
- `CurrentAffairsSearchOpenAI`
- `Speech`
- `WordBankImport`

不要把真实 `appsettings.json`、`appsettings.Development.json`、`docker.env`、证书或密钥提交到 Git。

### 启动后端

```powershell
cd EngLearning.Api
dotnet run --launch-profile http
```

默认地址：

```text
http://localhost:5071
```

常用入口：

```text
http://localhost:5071/health
http://localhost:5071/api/info
http://localhost:5071/swagger
```

### 启动 Web 前端

```powershell
cd eng-learning-web
npm install
npm run dev
```

默认访问：

```text
http://localhost:5173
```

如果需要指定后端地址，可以设置：

```powershell
$env:VITE_API_BASE_URL="http://localhost:5071"
npm run dev
```

### 打包 Web 前端

```powershell
cd eng-learning-web
npm run build
```

产物目录：

```text
eng-learning-web/dist
```

生产部署时通常不单独部署这个目录，而是复制到后端 `wwwroot`，由 ASP.NET Core 统一托管。

### 构建安卓端资源

```powershell
cd eng-app
npm install
npm run build:app
```

构建产物：

```text
eng-app/dist/build/app
```

该目录是 uni-app 安卓端资源，不是最终 APK。生成 APK 需要使用 HBuilderX 导入 `eng-app/dist/build/app` 后进行云打包或本地 Android 打包。

## 软件部署方法

### 方案一：Docker 部署

构建镜像：

```powershell
docker build -t eng-learning:latest .
```

导出镜像包：

```powershell
docker save -o deploy/eng-learning_latest.tar eng-learning:latest
```

服务器运行：

```bash
cd deploy
docker load -i eng-learning_latest.tar
docker compose up -d
```

默认访问：

```text
http://服务器IP:8080
```

Docker 配置文件：

```text
deploy/docker-compose.yml
deploy/docker.env.example
deploy/appsettings.Production.json
```

部署前复制并修改环境变量：

```powershell
Copy-Item .\deploy\docker.env.example .\deploy\docker.env
```

需要重点修改：

```env
ConnectionStrings__Default=Server=your-mysql-host;Port=3306;Database=eng_learning;User ID=your_user;Password=your_password;
OpenAI__ApiKey=CHANGE_ME
OpenAIOfficialDefault__ApiKey=CHANGE_ME
CurrentAffairsSearchOpenAI__ApiKey=CHANGE_ME
Speech__Providers__mimo__ApiKey=CHANGE_ME
Speech__Providers__openai-speech-local__ApiKey=CHANGE_ME
```

持久化目录：

```text
deploy/audio      -> /app/wwwroot/audio
deploy/keys       -> /app/.keys
deploy/wordbanks  -> /app/wordbanks
```

### 方案二：非 Docker 部署

先生成非 Docker 发布包：

```powershell
powershell.exe -ExecutionPolicy Bypass -File .\deploy\non-docker\build-release.ps1
```

生成文件：

```text
deploy/non-docker/eng-learning-web-dist.zip
deploy/non-docker/eng-learning-non-docker-release.zip
deploy/non-docker/eng-learning-app-android-dist.zip
```

`eng-learning-non-docker-release.zip` 已包含：

- 后端发布文件
- Web 前端 `wwwroot`
- `install-linux-systemd.sh`
- `install-windows-watchdog.ps1`
- `README.md`

#### Linux 后台守护部署

服务器需要先安装 ASP.NET Core Runtime 10.0。

上传并解压：

```bash
unzip eng-learning-non-docker-release.zip -d eng-learning
cd eng-learning
sudo bash install-linux-systemd.sh
```

脚本会创建 systemd 服务，默认服务名为 `eng-learning`，默认目录为 `/opt/eng-learning`，默认端口为 `8080`。

查看状态：

```bash
sudo systemctl status eng-learning
```

重启服务：

```bash
sudo systemctl restart eng-learning
```

修改环境变量：

```bash
sudo nano /etc/eng-learning.env
sudo systemctl restart eng-learning
```

访问：

```text
http://服务器IP:8080
```

#### Windows 后台守护部署

服务器需要先安装 ASP.NET Core Runtime 10.0。

管理员 PowerShell 执行：

```powershell
Expand-Archive .\eng-learning-non-docker-release.zip .\eng-learning
cd .\eng-learning
powershell.exe -ExecutionPolicy Bypass -File .\install-windows-watchdog.ps1
```

脚本会复制程序到：

```text
C:\EngLearning\app
```

并创建开机启动计划任务：

```text
EngLearningWebWatchdog
```

watchdog 会在后台检查端口是否监听，如果进程退出会自动重新拉起。

自定义目录和端口：

```powershell
powershell.exe -ExecutionPolicy Bypass -File .\install-windows-watchdog.ps1 -AppDir C:\EngLearning\app -Port 8080
```

访问：

```text
http://服务器IP:8080
```

## 生产配置注意事项

- 生产环境必须使用独立数据库账号，并按最小权限授权
- 不要上传真实 API Key、数据库密码、证书、私钥
- 如果使用反向代理，需要转发到应用端口，例如 `8080`
- 如果前端和后端不同源部署，需要正确配置 `Cors:AllowedOrigins`
- 生成音频目录和 DataProtection keys 目录需要持久化
- 修改配置后需要重启后端服务

## 常用检查命令

检查健康状态：

```bash
curl http://localhost:8080/health
```

检查 API 信息：

```bash
curl http://localhost:8080/api/info
```

检查 Linux 服务日志：

```bash
journalctl -u eng-learning -f
```

检查 Windows 监听端口：

```powershell
netstat -ano | Select-String ':8080'
```

## API 文档

后端启动后访问：

```text
/swagger
```

主要 API 分组：

- Auth：注册、登录、退出、当前用户
- Libraries / Words：词库、单词、抽词、搜索
- Articles：文章、对话、例句生成和保存
- Practices：阅读理解、完形填空、时事阅读
- Listening Practices：听力材料和题目
- Writing Practices：写作练习和批改
- Audio：TTS 配置和语音生成
- AI Settings：用户 AI 配置和模型测试
- Generation Jobs：后台生成任务日志
- Stats：学习统计
