FROM mcr.microsoft.com/playwright:v1.62.1-noble
WORKDIR /app
ENV NODE_ENV=production PLAYWRIGHT_BROWSERS_PATH=/ms-playwright PORT=3000
COPY package.json pnpm-lock.yaml pnpm-workspace.yaml ./
COPY apps/pdf-renderer/package.json apps/pdf-renderer/package.json
RUN corepack enable && pnpm install --frozen-lockfile --filter @civil-site/pdf-renderer
COPY apps/pdf-renderer apps/pdf-renderer
RUN pnpm --filter @civil-site/pdf-renderer build
EXPOSE 3000
CMD ["node", "apps/pdf-renderer/dist/server.js"]
