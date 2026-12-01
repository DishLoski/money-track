# Примеры запросов (curl)

В Windows PowerShell используйте `curl.exe` вместо `curl` и экранируйте кавычки, либо работайте в Git Bash. В Postman: метод + URL, Body → raw → JSON.

```bash
# Проверка живости
curl http://localhost:8080/health

# 1. Создать пользователя
curl -X POST http://localhost:8080/users -H "Content-Type: application/json" -d '{"name":"Anna","email":"anna@example.com"}'

# 2. Получить пользователя
curl http://localhost:8080/users/1

# 3. Добавить доход
curl -X POST http://localhost:8080/transactions -H "Content-Type: application/json" -d '{"userId":1,"type":"income","amount":50000,"category":"salary"}'

# 4. Добавить расход
curl -X POST http://localhost:8080/transactions -H "Content-Type: application/json" -d '{"userId":1,"type":"expense","amount":1500,"category":"food"}'

# 5. Список транзакций пользователя
curl "http://localhost:8080/transactions?userId=1"

# 6. Баланс
curl http://localhost:8080/transactions/balance/1

# 7. Уведомления
curl http://localhost:8080/notifications

# Негативные проверки
curl -X POST http://localhost:8080/transactions -H "Content-Type: application/json" -d '{"userId":999,"type":"income","amount":100}'   # 404 пользователь не найден
curl -X POST http://localhost:8080/users -H "Content-Type: application/json" -d '{"name":"Anna"}'                                      # 400 нет email
```
