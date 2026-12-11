FROM node:22-slim
WORKDIR /app
COPY package*.json ./
RUN npm ci --omit=dev || npm install --omit=dev
COPY src ./src
ENV AUTH_DIR=/data/auth
VOLUME ["/data"]
EXPOSE 3001
CMD ["node", "src/index.js"]
