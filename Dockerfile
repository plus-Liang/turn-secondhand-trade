# syntax=docker/dockerfile:1
# ---- 构建阶段 ----
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY SecondHandMvc.csproj ./
RUN dotnet restore
COPY . .
RUN dotnet publish SecondHandMvc.csproj -c Release -o /app/publish /p:UseAppHost=false

# ---- 运行阶段 ----
FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    ConnectionStrings__DefaultConnection="Data Source=/data/secondhand.db"
COPY --from=build /app/publish .
# SQLite 数据库与上传图片放在卷里，重建容器不丢数据
RUN mkdir -p /data /app/wwwroot/uploads
VOLUME ["/data", "/app/wwwroot/uploads"]
EXPOSE 8080
ENTRYPOINT ["dotnet", "SecondHandMvc.dll"]