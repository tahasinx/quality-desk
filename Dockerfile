FROM node:22-alpine AS web
WORKDIR /app/web
COPY web/package.json web/package-lock.json ./
RUN npm ci
COPY web/ ./
RUN npx vite build --outDir /app/wwwroot --emptyOutDir

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /app
COPY Directory.Build.props ./
COPY src/ src/
COPY --from=web /app/wwwroot src/QualityDesk.Api/wwwroot
RUN dotnet publish src/QualityDesk.Host -c Release -o /out

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /out .
# The folder is created here so that the volume mounted on it belongs to the app's own user.
RUN mkdir /keys && chown $APP_UID /keys
USER $APP_UID
ENV ASPNETCORE_HTTP_PORTS=8080 Keys__Folder=/keys
EXPOSE 8080
ENTRYPOINT ["dotnet", "QualityDesk.Host.dll"]
