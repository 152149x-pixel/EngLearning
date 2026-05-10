# EngLearning 非 Docker 部署说明

这个目录用于生成和运行非 Docker 发布包。发布包会把 Vue 前端放入 ASP.NET Core 的 `wwwroot`，最终由一个后端进程同时提供前端页面和 API。

## 生成发布包

在项目根目录执行：

```powershell
powershell.exe -ExecutionPolicy Bypass -File .\deploy\non-docker\build-release.ps1
```

生成文件：

```text
deploy/non-docker/eng-learning-web-dist.zip
deploy/non-docker/eng-learning-non-docker-release.zip
deploy/non-docker/eng-learning-app-android-dist.zip
```

## Linux 后台守护部署

服务器需要先安装 ASP.NET Core Runtime 10.0。

上传并解压 `eng-learning-non-docker-release.zip`：

```bash
unzip eng-learning-non-docker-release.zip -d eng-learning
cd eng-learning
sudo bash install-linux-systemd.sh
```

脚本会创建 systemd 服务：

```text
eng-learning
```

默认安装目录：

```text
/opt/eng-learning
```

默认环境变量文件：

```text
/etc/eng-learning.env
```

查看状态：

```bash
sudo systemctl status eng-learning
```

查看日志：

```bash
journalctl -u eng-learning -f
```

重启：

```bash
sudo systemctl restart eng-learning
```

## Windows 后台守护部署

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

并创建计划任务：

```text
EngLearningWebWatchdog
```

watchdog 会在后台检查端口，如果程序退出或端口不再监听，会自动重新启动。

自定义目录和端口：

```powershell
powershell.exe -ExecutionPolicy Bypass -File .\install-windows-watchdog.ps1 -AppDir C:\EngLearning\app -Port 8080
```

## 访问地址

```text
http://服务器IP:8080
```

常用接口：

```text
/health
/api/info
/swagger
```
