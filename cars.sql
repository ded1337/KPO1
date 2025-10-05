-- --- Создание таблиц ---

-- Создание таблицы Производители
CREATE TABLE manufacturers (
    id SERIAL PRIMARY KEY,        -- Уникальный идентификатор, автоинкремент
    name VARCHAR(255) NOT NULL UNIQUE -- Название производителя, обязательно, уникально
);

-- Создание таблицы Автомобили
CREATE TABLE cars (
    id SERIAL PRIMARY KEY,        -- Уникальный идентификатор, автоинкремент
    model VARCHAR(255) NOT NULL,  -- Модель автомобиля, обязательно
    manufacturer_id INTEGER NOT NULL, -- Ссылка на производителя, обязательно
    price NUMERIC(18, 2),         -- Цена (например, 25000.00)
    year INTEGER,                 -- Год выпуска
    FOREIGN KEY (manufacturer_id) REFERENCES manufacturers(id) -- Внешний ключ
);

-- --- Вставка тестовых данных ---

INSERT INTO manufacturers (name) VALUES
    ('Toyota'),
    ('Ford'),
    ('BMW');

INSERT INTO cars (model, manufacturer_id, price, year) VALUES
    ('Camry', 1, 25000.00, 2022),
    ('Focus', 2, 20000.00, 2021),
    ('X5', 3, 50000.00, 2023),
    ('Corolla', 1, 18000.00, 2020),
    ('Mustang', 2, 35000.00, 2023);

-- --- Создание функции (аналог хранимой процедуры) ---

CREATE OR REPLACE FUNCTION get_cars_by_year(p_year INTEGER)
RETURNS TABLE ( -- Определяем, какие столбцы вернет функция
    id INTEGER,
    model VARCHAR(255),
    manufacturer_name VARCHAR(255),
    price NUMERIC(18, 2),
    year INTEGER
) AS $$
BEGIN
    -- Запрос, который возвращает данные
    RETURN QUERY
    SELECT c.id, c.model, m.name, c.price, c.year
    FROM cars c
    JOIN manufacturers m ON c.manufacturer_id = m.id -- Соединяем с таблицей производителей
    WHERE c.year = p_year -- Фильтруем по году
    ORDER BY c.model; -- Сортируем по модели
END;
$$ LANGUAGE plpgsql; -- Указываем язык реализации функции

-- --- Пример вызова функции ---
-- SELECT * FROM get_cars_by_year(2023);