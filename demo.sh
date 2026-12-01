#!/bin/bash
# Демо-сценарий: запустить после `docker compose up -d --build` (Git Bash / Linux / macOS)
G=http://localhost:8080
echo "1) Создаём пользователя";  curl -s -X POST $G/users -H "Content-Type: application/json" -d '{"name":"Anna","email":"anna@example.com"}'; echo
echo "2) Добавляем доход";       curl -s -X POST $G/transactions -H "Content-Type: application/json" -d '{"userId":1,"type":"income","amount":50000,"category":"salary"}'; echo
echo "3) Добавляем расход";      curl -s -X POST $G/transactions -H "Content-Type: application/json" -d '{"userId":1,"type":"expense","amount":1500,"category":"food"}'; echo
echo "4) Список транзакций";     curl -s "$G/transactions?userId=1"; echo
echo "5) Баланс";                curl -s $G/transactions/balance/1; echo
echo "6) Уведомления";           curl -s $G/notifications; echo
