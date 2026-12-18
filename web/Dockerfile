# ---------- Stage 1: build the React app ----------
FROM node:24-alpine AS build
WORKDIR /app
COPY package.json package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY . .
RUN npm run build

# ---------- Stage 2: serve static files with nginx ----------
# nginx serves the built files and forwards /api/* to the .NET container,
# so the browser talks to ONE origin (no CORS needed in production).
FROM nginx:1.29-alpine
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/dist /usr/share/nginx/html
EXPOSE 80
