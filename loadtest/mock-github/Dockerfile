# Tiny zero-dependency mock of GitHub's GraphQL API. Serves canned profile JSON
# over TLS as api.github.com, and counts every call so we can prove the app's
# budget guard caps real outbound spend.
FROM node:24-alpine
WORKDIR /app
COPY server.mjs .
EXPOSE 443 9099
# Drop to the non-root user the node image ships (local test helper, but keep it clean).
USER node
CMD ["node", "server.mjs"]
