# =============================================================
# DocMind — development automation
# All commands assume you're in the repo root.
# =============================================================

SHELL := /usr/bin/env bash
.DEFAULT_GOAL := help
.PHONY: help setup up down reset logs pull-models test scan-secrets format doctor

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
