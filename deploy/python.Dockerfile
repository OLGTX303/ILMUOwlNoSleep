# One image recipe for the three FastAPI services (build context = the service folder).
FROM python:3.12-slim
ARG APP
ARG PORT
ENV APP=${APP} PORT=${PORT} PYTHONUNBUFFERED=1
WORKDIR /srv
COPY . .
RUN if [ -f requirements.txt ]; then pip install --no-cache-dir -r requirements.txt; else pip install --no-cache-dir .; fi
CMD uvicorn "$APP" --host 0.0.0.0 --port "$PORT" --proxy-headers --forwarded-allow-ips="*"
