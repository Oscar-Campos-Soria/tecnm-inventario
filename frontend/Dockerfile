# Pantallas + nginx (HTTPS en WEB_PORT y proxy de la API en API_PORT; 6010 y 6011 por omisión). Contexto: frontend/.
FROM node:22-alpine AS build
WORKDIR /src
COPY package.json package-lock.json ./
RUN npm ci
COPY . .
# La SPA llama a la API en su propio puerto (https://<host>:<API_PORT>); se fija al compilar.
ARG VITE_API_BASE_URL
ENV VITE_API_BASE_URL=$VITE_API_BASE_URL
RUN npm run build

FROM nginx:1.27-alpine
# El entrypoint de la imagen sustituye ${PUBLIC_HOST}, ${WEB_PORT} y ${API_PORT} en las plantillas al arrancar.
COPY nginx/default.conf.template /etc/nginx/templates/default.conf.template
COPY --from=build /src/dist /usr/share/nginx/html
EXPOSE 6010 6011
