# =============================================================
# DocMind — development automation
# All commands assume you're in the repo root.
# =============================================================

SHELL := /usr/bin/env bash
.DEFAULT_GOAL := help
.PHONY: help setup up down reset logs ps health pull-models test scan-secrets format doctor wait-healthy frontend-install frontend-dev frontend-build frontend-test

COMPOSE := docker compose

## help: Show this help.
help:
	@echo "DocMind — available targets:"
	@grep -E '^## ' $(MAKEFILE_LIST) | sed 's/## /  /'

## setup: Install git hooks and validate local toolchain.
setup: doctor
	@echo "▶ installing npm dependencies (husky, lint-staged, commitlint, prettier)"
	@npm install --silent
	@echo "▶ installing husky hooks"
	@npx husky
	@echo "✔ setup complete — hooks active"

## doctor: Check required tools are installed.
doctor:
	@echo "▶ checking toolchain"
	@command -v docker >/dev/null 2>&1 || { echo "✖ docker missing"; exit 1; }
	@command -v node >/dev/null 2>&1 || { echo "✖ node missing (need 20+)"; exit 1; }
	@command -v dotnet >/dev/null 2>&1 || { echo "✖ dotnet missing (need 9+)"; exit 1; }
	@command -v trufflehog >/dev/null 2>&1 || { echo "✖ trufflehog missing — brew install trufflehog"; exit 1; }
	@echo "✔ toolchain OK"

## up: Start the full Docker stack in background.
up:
	@test -f .env || { echo "✖ .env missing — copy from .env.example"; exit 1; }
	$(COMPOSE) up -d

## down: Stop the stack, preserve volumes.
down:
	$(COMPOSE) down

## reset: Stop the stack AND DELETE ALL DATA VOLUMES. Dev only.
reset:
	@echo "⚠  This will delete all persistent data. Ctrl-C to cancel."
	@sleep 5
	$(COMPOSE) down -v

## logs: Tail logs from all services.
logs:
	$(COMPOSE) logs -f --tail=100

## ps: Show container status summary.
ps:
	$(COMPOSE) ps

## health: Show healthcheck status for all services.
health:
	@$(COMPOSE) ps --format '{{.Name}}\t{{.Status}}' | column -t -s $$'\t'

## wait-healthy: Block until all services report healthy (dev aid).
wait-healthy:
	@echo "▶ waiting for all services to become healthy..."
	@deadline=$$(( $$(date +%s) + 180 )); \
	while :; do \
	  pending=$$($(COMPOSE) ps --format '{{.Name}} {{.State}} {{.Health}}' \
	    | awk '$$2 == "running" && $$3 != "healthy" && $$3 != "" { print $$1 }'); \
	  [ -z "$$pending" ] && { echo "✔ all healthy"; exit 0; }; \
	  [ $$(date +%s) -gt $$deadline ] && { echo "✖ timeout, still pending:"; echo "$$pending"; exit 1; }; \
	  echo "  pending: $$(echo $$pending | tr '\n' ' ')"; sleep 5; \
	done

## pull-models: Pull required Ollama models into the ollama container.
pull-models:
	$(COMPOSE) exec ollama ollama pull bge-m3
	$(COMPOSE) exec ollama ollama pull gemma3

## test: Run .NET unit tests.
test:
	@if [ -d src ] && ls src/*.sln >/dev/null 2>&1; then \
		dotnet test src --nologo --verbosity minimal; \
	else \
		echo "  (no .NET solution yet)"; \
	fi

## scan-secrets: Full TruffleHog scan across git history.
scan-secrets:
	@command -v trufflehog >/dev/null 2>&1 || { echo "✖ trufflehog missing"; exit 1; }
	trufflehog git "file://$$(pwd)" \
		--only-verified \
		--no-update \
		--exclude-paths .trufflehog-exclude

## format: Run prettier across the repo.
format:
	@npm run format:write --silent

## frontend-install: Install SPA dependencies.
frontend-install:
	cd frontend/docmind-spa && npm ci

## frontend-dev: Serve SPA at http://localhost:4200.
frontend-dev:
	cd frontend/docmind-spa && npm start

## frontend-build: Production build of the SPA.
frontend-build:
	cd frontend/docmind-spa && npm run build -- --configuration=production

## frontend-test: Run SPA tests headless.
frontend-test:
	cd frontend/docmind-spa && npx ng test --watch=false --browsers=ChromeHeadless
