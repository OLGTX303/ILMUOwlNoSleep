# Build the React app, then serve it with nginx, which also proxies the three APIs on the same origin
# (the paths the app already uses in development: /backend, /ai-engine, /twin-bridge).
FROM node:22-alpine AS build
WORKDIR /app
COPY package*.json ./
RUN npm ci --ignore-scripts
COPY . .
RUN npm run build

FROM nginx:1.27-alpine
COPY --from=build /app/dist /usr/share/nginx/html
COPY --from=build /app/web.nginx.conf /etc/nginx/templates/default.conf.template
