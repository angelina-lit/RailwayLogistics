-- Таблица пользователей
CREATE TABLE IF NOT EXISTS "Users" (
    "Id" SERIAL PRIMARY KEY,
    "Username" VARCHAR(50) UNIQUE NOT NULL,
    "PasswordHash" VARCHAR(255) NOT NULL,
    "Email" VARCHAR(100) NOT NULL,
    "FullName" VARCHAR(100) NOT NULL,
    "Role" VARCHAR(20) NOT NULL DEFAULT 'User',
    "CreatedAt" TIMESTAMP NOT NULL DEFAULT NOW(),
    "IsActive" BOOLEAN NOT NULL DEFAULT true
);

-- Таблица refresh токенов
CREATE TABLE IF NOT EXISTS "RefreshTokens" (
    "Id" SERIAL PRIMARY KEY,
    "UserId" INTEGER NOT NULL REFERENCES "Users"("Id") ON DELETE CASCADE,
    "Token" VARCHAR(255) UNIQUE NOT NULL,
    "ExpiresAt" TIMESTAMP NOT NULL,
    "CreatedAt" TIMESTAMP NOT NULL DEFAULT NOW(),
    "IsRevoked" BOOLEAN NOT NULL DEFAULT false
);

-- Индексы для оптимизации
CREATE INDEX IF NOT EXISTS "idx_users_username" ON "Users"("Username");
CREATE INDEX IF NOT EXISTS "idx_refresh_tokens_token" ON "RefreshTokens"("Token");
CREATE INDEX IF NOT EXISTS "idx_refresh_tokens_user_id" ON "RefreshTokens"("UserId");

-- Создание тестового администратора
-- Username: admin, Password: admin123
INSERT INTO "Users" ("Username", "PasswordHash", "Email", "FullName", "Role", "CreatedAt", "IsActive")
VALUES ('admin', '$2a$11$rQZX8qVZ5yKZ5yKZ5yKZ5uO5yKZ5yKZ5yKZ5yKZ5yKZ5yKZ5yKZ5y', 'admin@railway.com', 'Администратор', 'Admin', NOW(), true)
ON CONFLICT ("Username") DO NOTHING;

-- Создание тестового пользователя  
-- Username: user, Password: user123
INSERT INTO "Users" ("Username", "PasswordHash", "Email", "FullName", "Role", "CreatedAt", "IsActive")
VALUES ('user', '$2a$11$rQZX8qVZ5yKZ5yKZ5yKZ5uO5yKZ5yKZ5yKZ5yKZ5yKZ5yKZ5yKZ5y', 'user@railway.com', 'Пользователь', 'User', NOW(), true)
ON CONFLICT ("Username") DO NOTHING;

-- Примечание: Пароли нужно будет обновить после первого запуска через регистрацию
-- или использовать endpoint для создания пользователей с правильными хешами
