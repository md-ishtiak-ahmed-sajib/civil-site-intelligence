ARG NODE_IMAGE=node:24-trixie-slim@sha256:0711b541c1c33a8a530ac4f0d391baa9a15b3d804695b1b24a47daa5fb60e74d
ARG CHROME_VERSION=152.0.7977.42
ARG CHROME_HEADLESS_SHELL_SHA256=129686a270d84ac4637c614802c554634aa827aa13214216f81e0a0b9410f8cf

FROM ${NODE_IMAGE} AS build
WORKDIR /app
COPY package.json pnpm-lock.yaml pnpm-workspace.yaml ./
COPY apps/pdf-renderer/package.json apps/pdf-renderer/package.json
RUN corepack enable && pnpm install --frozen-lockfile --filter @civil-site/pdf-renderer
COPY apps/pdf-renderer apps/pdf-renderer
RUN pnpm --filter @civil-site/pdf-renderer build \
    && pnpm --filter @civil-site/pdf-renderer deploy --prod --legacy /deploy

FROM ${NODE_IMAGE} AS final
ARG CHROME_VERSION
ARG CHROME_HEADLESS_SHELL_SHA256
WORKDIR /app
ENV NODE_ENV=production \
    PLAYWRIGHT_CHROMIUM_EXECUTABLE_PATH=/opt/chrome/chrome-headless-shell \
    PORT=3000
COPY --from=build --chown=node:node /deploy .
RUN apt-get update \
    && DEBIAN_FRONTEND=noninteractive apt-get upgrade -y \
    && DEBIAN_FRONTEND=noninteractive apt-get install -y --no-install-recommends \
        ca-certificates curl unzip \
        fonts-liberation fonts-noto-color-emoji fonts-unifont \
        libasound2t64 libatk-bridge2.0-0t64 libatk1.0-0t64 libatspi2.0-0t64 \
        libcairo2 libcups2t64 libdbus-1-3 libdrm2 libgbm1 libglib2.0-0t64 \
        libnspr4 libnss3 libpango-1.0-0 libx11-6 libxcb1 libxcomposite1 \
        libxdamage1 libxext6 libxfixes3 libxkbcommon0 libxrandr2 \
    && curl --fail --location --retry 3 \
        --output /tmp/chrome.zip \
        "https://storage.googleapis.com/chrome-for-testing-public/${CHROME_VERSION}/linux64/chrome-headless-shell-linux64.zip" \
    && echo "${CHROME_HEADLESS_SHELL_SHA256}  /tmp/chrome.zip" | sha256sum --check --strict \
    && unzip -q /tmp/chrome.zip -d /opt \
    && mv /opt/chrome-headless-shell-linux64 /opt/chrome \
    && chown -R node:node /opt/chrome \
    && rm -f /tmp/chrome.zip \
    && apt-get purge -y --auto-remove curl unzip \
    && rm -rf /var/lib/apt/lists/* \
        /usr/local/lib/node_modules/npm \
        /usr/local/lib/node_modules/corepack \
        /usr/local/bin/npm \
        /usr/local/bin/npx \
        /usr/local/bin/corepack
USER node
EXPOSE 3000
CMD ["node", "dist/server.js"]
