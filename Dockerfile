FROM node:22-alpine AS frontend-build
WORKDIR /src/frontend
COPY frontend/package*.json ./
RUN npm ci
COPY frontend/ ./
# Avatar allow-list shared with the backend (F062).
COPY shared/ /src/shared/
ARG VITE_API_BASE_URL=
# Public privacy contact shown on /privacy (privacy.md §9). Set in Render; Render passes env vars as Docker build args.
ARG VITE_PRIVACY_CONTACT=
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine AS backend-build
WORKDIR /src
COPY backend/ ./backend/
COPY shared/ ./shared/
RUN dotnet publish backend/WordGame.Api/WordGame.Api.csproj -c Release -o /out

FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine
WORKDIR /app
COPY --from=backend-build /out ./
COPY --from=frontend-build /src/frontend/dist ./wwwroot
ENV ASPNETCORE_ENVIRONMENT=Production ASPNETCORE_HTTP_PORTS=10000
EXPOSE 10000
USER $APP_UID
ENTRYPOINT ["dotnet", "WordGame.Api.dll"]
