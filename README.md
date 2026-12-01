# Money Track — трекер доходов и расходов (микросервисы)

Финальный проект по дисциплине DevOps. Система из 4 микросервисов и PostgreSQL, запускается одной командой через Docker Compose.

## Описание системы

Пользователь регистрируется, добавляет доходы и расходы и смотрит баланс. Каждое добавление транзакции вызывает уведомление (имитация — запись в лог).

## Архитектура

Схемы C4 (три уровня) лежат в `docs/`:

| Уровень | Файл |
|---|---|
| 1. Context | `docs/c4-1-context.png` |
| 2. Container | `docs/c4-2-container.png` |
| 3. Component (transactions-service) | `docs/c4-3-component.png` |
| Редактируемый вариант (3 страницы) | `docs/architecture-c4.drawio` (открыть на app.diagrams.net) |
| PDF со всеми уровнями | `docs/architecture-c4.pdf` |

```
Client -> API Gateway -> Users Service ---------> PostgreSQL
                      -> Transactions Service --> PostgreSQL
                            |-> (HTTP) Users Service        (проверка пользователя)
                            |-> (HTTP) Notification Service (уведомление в лог)
```

## Сервисы

| Сервис | Порт (внутри сети) | Ответственность |
|---|---|---|
| api-gateway | 8080 (опубликован наружу) | Единая точка входа, маршрутизация запросов |
| users-service | 5001 | Создание и получение пользователей (PostgreSQL, таблица `users`) |
| transactions-service | 5002 | Доходы/расходы, баланс (PostgreSQL, таблица `transactions`); по HTTP обращается к users-service и notification-service |
| notification-service | 5003 | Имитация уведомлений: пишет сообщения в лог |
| db | 5432 | PostgreSQL 16, данные в volume `db_data` |

## Технологии

C# / .NET 8 (ASP.NET Core Minimal API), Npgsql, PostgreSQL 16, Docker, Docker Compose, draw.io, curl / Postman.

## Запуск

Нужен запущенный Docker Desktop.

```bash
docker compose up -d --build
docker compose ps
```

Все 5 контейнеров должны быть в статусе `running` (db — `healthy`).

Логи:

```bash
docker compose logs -f
docker compose logs notification-service
```

Остановка: `docker compose down` (данные сохраняются в volume). Полная очистка вместе с данными: `docker compose down -v`.

## Конфигурация

Все настройки (порты, строки подключения, адреса сервисов) передаются через `environment` в `docker-compose.yml`, в коде ничего не захардкожено.

## API (через gateway, `http://localhost:8080`)

| Метод | Путь | Описание |
|---|---|---|
| POST | /users | Создать пользователя `{"name","email"}` |
| GET | /users | Список пользователей |
| GET | /users/{id} | Пользователь по id |
| POST | /transactions | Добавить транзакцию `{"userId","type","amount","category"}`, type = `income` или `expense` |
| GET | /transactions?userId=1 | Список транзакций |
| GET | /transactions/{id} | Транзакция по id |
| GET | /transactions/balance/{userId} | Доходы, расходы, баланс |
| GET | /notifications | Последние уведомления |

## Проверка (curl)

Автоматически: `bash demo.sh` (Git Bash / Linux / macOS). Вручную — см. `docs/curl-examples.md`.

Пример сценария:

```bash
curl -X POST http://localhost:8080/users -H "Content-Type: application/json" -d '{"name":"Anna","email":"anna@example.com"}'
# {"email":"anna@example.com","id":1,"name":"Anna"}

curl -X POST http://localhost:8080/transactions -H "Content-Type: application/json" -d '{"userId":1,"type":"income","amount":50000,"category":"salary"}'
# {"amount":50000.0,"category":"salary","id":1,"type":"income","userId":1}

curl http://localhost:8080/transactions/balance/1
# {"balance":50000.0,"expense":0.0,"income":50000.0,"userId":1}
```

## Проверка сохранения данных

```bash
docker compose down
docker compose up -d
curl http://localhost:8080/users     # пользователь на месте
```

## Подтверждение работы (вставить скриншоты / вывод)

- [ ] Вывод `docker compose up -d --build`
- [ ] Вывод `docker compose ps`
- [ ] Вывод `demo.sh` / curl-запросов
- [ ] Вывод `docker compose logs notification-service`
- [ ] Проверка данных после `down` / `up`

Скриншоты сложить в `docs/screenshots/`.

## Структура репозитория

```
money-track/
├── api-gateway/           Program.cs, *.csproj, Dockerfile
├── users-service/         Program.cs, *.csproj, Dockerfile
├── transactions-service/  Program.cs, *.csproj, Dockerfile
├── notification-service/  Program.cs, *.csproj, Dockerfile
├── docs/                  C4-схемы (drawio, png, pdf), curl-примеры, шпаргалка
├── docker-compose.yml
├── demo.sh
└── README.md
```
