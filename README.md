# DataForge

DataForge генерирует YAML-спецификации синтетических тестовых данных по текстовому описанию. Фронтенд работает на React и Vite, API и воркер — на .NET. API ставит задачи в очередь RabbitMQ и хранит их статусы и результаты в PostgreSQL.

## Что понадобится

- .NET 10 SDK.
- Node.js 20.19 или новее в ветке 20.x либо Node.js 22.12 и выше. Требуется npm 11 или новее.
- Docker Desktop с Docker Compose.
- JetBrains Rider для запуска через IDE.
- Ключ API DeepSeek для генерации спецификаций.

## Настройка ключа DeepSeek

Один раз сохраните ключ в .NET User Secrets воркера. Выполните команды в PowerShell из корня репозитория и вставьте ключ по запросу.

```powershell
$deepSeekKey = Read-Host "Ключ API DeepSeek" -AsSecureString
dotnet user-secrets set "ModelClient:ApiKey" ([System.Net.NetworkCredential]::new('', $deepSeekKey).Password) --project backend/TestingDataFactory.Worker
```

## Запуск через Rider

1. Запустите Docker Desktop. Из корня репозитория поднимите PostgreSQL и RabbitMQ. Команда дождётся готовности обоих сервисов. [Конфигурация Compose](compose.yaml)

   ```powershell
   docker compose up -d --wait
   ```

2. Откройте [TestingDataFactory.slnx](TestingDataFactory.slnx) в Rider. Выберите конфигурацию **Frontend + Backend** и нажмите **Run**. Она запускает фронтенд, API и воркер. API и воркер автоматически применяют миграции в окружении Development. [Конфигурация Rider](<.run/Frontend + Backend.run.xml>)
3. Откройте приложение. Если порт по умолчанию занят, используйте адрес, который напечатал Vite. [Фронтенд на порту 5173](http://127.0.0.1:5173/)

## Демонстрация генерации

1. Зарегистрируйтесь или войдите в приложение.
2. На странице **«Новый проект»** введите описание и нажмите **«Создать черновик»**. Можно использовать этот пример.

   > Создай YAML-спецификацию для таблицы покупателей интернет-магазина. У каждого покупателя есть UUID как первичный ключ и дата регистрации.

3. Дождитесь появления блока **«Черновик спецификации»** под формой. Готовый YAML можно скопировать или скачать.

## Целочисленные ключи в конструкторе

Для первичного ключа `int` конструктор создаёт последовательность с шагом 1. По умолчанию она начинается с 1. Чтобы получить 500 идентификаторов от 10001 до 10500, задайте 500 строк и укажите 10001 в поле «Начальное значение». В YAML это поле записывается как `min`.

Для уникального поля `int` без границ генератор выдаёт числа от 1 до количества строк в случайном порядке без повторов. Если задан только минимум, диапазон начинается с него. Если заданы обе границы, в диапазоне должно хватать значений для всех строк.

В загруженных схемах генератор учитывает `max` и явно заданные распределения `normal` и `lognormal`. Их можно изменить в YAML.

## Запуск из терминалов

Поднимите инфраструктуру командой `docker compose up -d --wait`. Затем откройте три терминала в корне репозитория и запустите по одному процессу в каждом.

**API**

```powershell
dotnet run --project backend/TestingDataFactory.Api --launch-profile http
```

**Воркер**

```powershell
dotnet run --project backend/TestingDataFactory.Worker --launch-profile TestingDataFactory.SpecificationWorker
```

**Фронтенд**

```powershell
cd frontend
npm install
npm run dev
```

## Хранение датасетов в Yandex Object Storage

Создайте приватный бакет и статический ключ сервисного аккаунта. Для загрузки и скачивания файлов дайте аккаунту роль `storage.uploader` на этот бакет. [Управление доступом к Object Storage](https://yandex.cloud/ru/docs/storage/security/)

Передайте API параметры через переменные окружения. Значения ключа храните в настройках секретов окружения.

| Переменная | Значение |
| --- | --- |
| `DatasetStorage__Enabled` | `true` включает сохранение. По умолчанию `false`. |
| `DatasetStorage__Bucket` | Имя существующего приватного бакета. |
| `DatasetStorage__AccessKeyId` | Идентификатор статического ключа. |
| `DatasetStorage__SecretAccessKey` | Секретная часть статического ключа. |
| `DatasetStorage__Endpoint` | По умолчанию `https://s3.yandexcloud.net`. |
| `DatasetStorage__Region` | По умолчанию `ru-central1`. |

`POST /api/datasets/generate` принимает `projectId` в теле запроса. Включённое хранилище сохраняет CSV, ZIP или JSON перед выдачей файла и возвращает `X-Dataset-Id`. PostgreSQL хранит метаданные с `ProjectId`, а владелец может скачать файл через `GET /api/datasets/{id}/download`. `GET /api/datasets?projectId=<uuid>` возвращает все сохранённые файлы проекта, начиная с новых.

Миграция `AddDatasetProject` удаляет старые записи метаданных, для которых проект неизвестен. В Development API применяет миграции при запуске.

## Локальные адреса

| Сервис | Адрес |
| --- | --- |
| Фронтенд | [127.0.0.1:5173](http://127.0.0.1:5173/) |
| API | [Проверка готовности](http://localhost:5141/api/health) · [Swagger](http://localhost:5141/swagger) |
| Панель RabbitMQ | [127.0.0.1:15672](http://127.0.0.1:15672/) · логин `dataforge`, пароль `dataforge-local` |
| PostgreSQL | `127.0.0.1:5432` · база `testing_data_factory` |

## Остановка

Остановите конфигурацию Rider или процессы в терминалах. Затем из корня репозитория остановите PostgreSQL и RabbitMQ.

```powershell
docker compose down
```

Данные сохраняются в томах Docker и будут доступны при следующем запуске.
