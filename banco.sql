DROP DATABASE IF EXISTS petcare;
CREATE DATABASE petcare CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;
USE petcare;

CREATE TABLE tutores (
    id INT AUTO_INCREMENT PRIMARY KEY,
    nome VARCHAR(100) NOT NULL,
    telefone VARCHAR(30) NOT NULL,
    email VARCHAR(150) NOT NULL UNIQUE
);

CREATE TABLE pets (
    id INT AUTO_INCREMENT PRIMARY KEY,
    nome VARCHAR(60) NOT NULL,
    especie VARCHAR(20) NOT NULL,
    raca VARCHAR(60) NULL,
    data_nascimento DATE NOT NULL,
    peso_kg DECIMAL(6,2) NOT NULL,
    tutor_id INT NOT NULL,
    CONSTRAINT fk_pets_tutor
        FOREIGN KEY (tutor_id) REFERENCES tutores(id)
        ON DELETE RESTRICT
);

CREATE TABLE usuarios (
    id INT AUTO_INCREMENT PRIMARY KEY,
    nome VARCHAR(100) NOT NULL,
    email VARCHAR(150) NOT NULL UNIQUE,
    senha_hash VARCHAR(255) NOT NULL
);

CREATE TABLE tokens (
    id INT AUTO_INCREMENT PRIMARY KEY,
    usuario_id INT NOT NULL,
    token CHAR(64) NOT NULL UNIQUE,
    expira_em DATETIME NOT NULL,
    INDEX idx_tokens_expira_em (expira_em),
    INDEX idx_tokens_usuario_id (usuario_id),
    CONSTRAINT fk_tokens_usuario
        FOREIGN KEY (usuario_id) REFERENCES usuarios(id)
        ON DELETE CASCADE
);

-- 5 tutores (o tutor 5 começa sem pets para facilitar o teste de DELETE 204)
INSERT INTO tutores (nome, telefone, email) VALUES
('Ana Paula Silva', '(61) 99911-1001', 'ana.silva@email.com'),
('Bruno Costa', '(61) 99911-1002', 'bruno.costa@email.com'),
('Carla Mendes', '(61) 99911-1003', 'carla.mendes@email.com'),
('Diego Rocha', '(61) 99911-1004', 'diego.rocha@email.com'),
('Fernanda Lima', '(61) 99911-1005', 'fernanda.lima@email.com');

-- 10 pets (vários tutores com mais de 1 pet)
INSERT INTO pets (nome, especie, raca, data_nascimento, peso_kg, tutor_id) VALUES
('Thor', 'cachorro', 'Golden Retriever', '2021-03-15', 32.50, 1),
('Mel', 'cachorro', 'Shih Tzu', '2022-07-10', 5.80, 1),
('Luna', 'gato', 'Siamês', '2020-11-02', 4.10, 1),
('Bidu', 'cachorro', 'SRD', '2019-05-20', 14.00, 2),
('Nina', 'gato', 'Persa', '2023-01-12', 3.60, 2),
('Loro', 'ave', 'Calopsita', '2022-09-05', 0.12, 2),
('Pipoca', 'roedor', 'Hamster Sírio', '2024-02-18', 0.15, 3),
('Fred', 'gato', NULL, '2021-08-30', 4.90, 3),
('Rex', 'cachorro', 'Pastor Alemão', '2020-04-22', 36.20, 4),
('Jabuti', 'outro', 'Jabuti-piranga', '2018-06-01', 2.40, 4);

-- Usuário de teste (login: admin@petcare.com | senha: 123456)
INSERT INTO usuarios (nome, email, senha_hash) VALUES
('Recepção PetCare', 'admin@petcare.com', SHA2(CONCAT('petcare_2026_', '123456'), 256));


/**
USE petcare;

DELIMITER $$

CREATE PROCEDURE listar_pets(IN p_pet_id INT)
BEGIN
    SELECT
        p.id,
        p.nome,
        p.especie,
        p.raca,
        p.data_nascimento,
        p.peso_kg,
        p.tutor_id,
        t.nome AS tutor_nome
    FROM pets p
    INNER JOIN tutores t ON t.id = p.tutor_id
    WHERE p_pet_id IS NULL OR p.id = p_pet_id
    ORDER BY p.id;
END$$

DELIMITER ;

CALL listar_pets(NULL);
CALL listar_pets(1);
