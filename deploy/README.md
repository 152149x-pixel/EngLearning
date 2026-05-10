# EngLearning Docker 部署说明

这个目录用于 Docker 方式部署 EngLearning。

## 文件说明

- `docker-compose.yml`：Docker Compose 运行配置。
- `docker.env.example`：环境变量模板，只放部署时必须修改或需要保密的值。
- `appsettings.Production.example.json`：生产配置模板。
- `load-and-run.ps1`：Windows 一键加载镜像并启动容器。
- `load-and-run.sh`：Linux 一键加载镜像并启动容器。
- `eng-learning_latest.tar`：本地构建生成的镜像包，不提交 Git。
- `docker.env`：真实环境变量文件，不提交 Git。
- `appsettings.Production.json`：真实生产配置文件，不提交 Git。
- `audio/`、`keys/`、`wordbanks/`：运行时持久化目录，不提交 Git。

## 首次部署

复制配置模板：

```bash
cp docker.env.example docker.env
cp appsettings.Production.example.json appsettings.Production.json
```

修改：

- `docker.env`：数据库连接、AI Key、TTS Key。
- `appsettings.Production.json`：非敏感默认配置、CORS、词库目录、TTS 地址。

导入镜像并启动：

```bash
docker load -i eng-learning_latest.tar
docker compose up -d
```

访问：

```text
http://服务器IP:8080
```

## Windows 启动

```powershell
.\load-and-run.ps1
```

## Linux 启动

```bash
chmod +x ./load-and-run.sh
./load-and-run.sh
```

## 常用命令

查看容器：

```bash
docker ps --filter name=eng-learning
```

查看日志：

```bash
docker logs -f eng-learning
```

重启：

```bash
docker compose restart
```

停止：

```bash
docker compose down
```
