FROM mcr.microsoft.com/playwright:v1.62.1-noble AS build
WORKDIR /app
COPY package.json pnpm-lock.yaml pnpm-workspace.yaml ./
COPY apps/pdf-renderer/package.json apps/pdf-renderer/package.json
RUN corepack enable && pnpm install --frozen-lockfile --filter @civil-site/pdf-renderer
COPY apps/pdf-renderer apps/pdf-renderer
RUN pnpm --filter @civil-site/pdf-renderer build \
    && pnpm --filter @civil-site/pdf-renderer deploy --prod --legacy /deploy

FROM mcr.microsoft.com/playwright:v1.62.1-noble AS final
WORKDIR /app
ENV NODE_ENV=production PLAYWRIGHT_BROWSERS_PATH=/ms-playwright PORT=3000
COPY --from=build --chown=pwuser:pwuser /deploy .
USER pwuser
EXPOSE 3000
CMD ["node", "dist/server.js"]
