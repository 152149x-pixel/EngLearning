FROM node:24-alpine AS web-build
WORKDIR /src/eng-learning-web

COPY eng-learning-web/package*.json ./
RUN npm ci

COPY eng-learning-web/ ./
ARG VITE_API_BASE_URL=
ENV VITE_API_BASE_URL=${VITE_API_BASE_URL}
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS api-build
WORKDIR /src

COPY EngLearning.Api/EngLearning.Api.csproj EngLearning.Api/
RUN dotnet restore EngLearning.Api/EngLearning.Api.csproj

COPY EngLearning.Api/ EngLearning.Api/
COPY --from=web-build /src/eng-learning-web/dist/ EngLearning.Api/wwwroot/
RUN dotnet publish EngLearning.Api/EngLearning.Api.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

COPY --from=api-build /app/publish .

ENTRYPOINT ["dotnet", "EngLearning.Api.dll"]
