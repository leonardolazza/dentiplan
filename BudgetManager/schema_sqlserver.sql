-- ============================================================================
-- SCRIPT DDL - MIGRACIÓN A SQL SERVER (T-SQL)
-- ============================================================================
-- Este script define la estructura de las tablas en SQL Server.
-- Se incorpora el soporte para borrado lógico (soft delete) mediante la columna 'activo'.
-- Se configuran índices y constraints necesarios para asegurar la integridad referencial.
-- ============================================================================

-- Crear tabla de Clientes
CREATE TABLE Clientes (
    id INT IDENTITY(1,1) NOT NULL,
    nombre NVARCHAR(150) NOT NULL,
    contacto NVARCHAR(100) NOT NULL,
    dni NVARCHAR(20) NULL,
    activo BIT NOT NULL CONSTRAINT DF_Clientes_activo DEFAULT 1,
    CONSTRAINT PK_Clientes PRIMARY KEY CLUSTERED (id)
);
GO

-- Crear tabla de Presupuestos
CREATE TABLE Presupuestos (
    id INT IDENTITY(1,1) NOT NULL,
    id_cliente INT NOT NULL,
    descripcion NVARCHAR(MAX) NOT NULL,
    monto_total DECIMAL(18,2) NOT NULL,
    mes_aviso INT NOT NULL,
    tratamiento NVARCHAR(150) NULL,
    estado NVARCHAR(50) NULL,
    doctor NVARCHAR(100) NULL,
    validez_dias INT NULL DEFAULT 15,
    activo BIT NOT NULL CONSTRAINT DF_Presupuestos_activo DEFAULT 1,
    CONSTRAINT PK_Presupuestos PRIMARY KEY CLUSTERED (id),
    CONSTRAINT FK_Presupuestos_Clientes FOREIGN KEY (id_cliente) REFERENCES Clientes (id),
    CONSTRAINT CK_Presupuestos_mes_aviso CHECK (mes_aviso BETWEEN 1 AND 12)
);
GO

-- Crear tabla de Cuotas
CREATE TABLE Cuotas (
    id INT IDENTITY(1,1) NOT NULL,
    id_presupuesto INT NOT NULL,
    concepto NVARCHAR(100) NOT NULL,
    fecha_limite DATETIME NULL,
    monto DECIMAL(18,2) NOT NULL,
    modalidad NVARCHAR(50) NOT NULL,
    activo BIT NOT NULL CONSTRAINT DF_Cuotas_activo DEFAULT 1,
    CONSTRAINT PK_Cuotas PRIMARY KEY CLUSTERED (id),
    CONSTRAINT FK_Cuotas_Presupuestos FOREIGN KEY (id_presupuesto) REFERENCES Presupuestos(id)
);
GO

-- Crear tabla de Pagos
CREATE TABLE Pagos (
    id INT IDENTITY(1,1) NOT NULL,
    id_presupuesto INT NOT NULL,
    monto_pagado DECIMAL(18,2) NOT NULL,
    fecha_pago DATETIME NOT NULL CONSTRAINT DF_Pagos_fecha_pago DEFAULT GETDATE(),
    activo BIT NOT NULL CONSTRAINT DF_Pagos_activo DEFAULT 1,
    CONSTRAINT PK_Pagos PRIMARY KEY CLUSTERED (id),
    CONSTRAINT FK_Pagos_Presupuestos FOREIGN KEY (id_presupuesto) REFERENCES Presupuestos (id)
);
GO

-- Crear tabla de Anotaciones (Historial de anotaciones del cliente)
CREATE TABLE Anotaciones (
    id INT IDENTITY(1,1) NOT NULL,
    id_cliente INT NOT NULL,
    anotacion NVARCHAR(MAX) NOT NULL,
    fecha_registro DATETIME NOT NULL CONSTRAINT DF_Anotaciones_fecha_registro DEFAULT GETDATE(),
    activo BIT NOT NULL CONSTRAINT DF_Anotaciones_activo DEFAULT 1,
    CONSTRAINT PK_Anotaciones PRIMARY KEY CLUSTERED (id),
    CONSTRAINT FK_Anotaciones_Clientes FOREIGN KEY (id_cliente) REFERENCES Clientes (id)
);
GO

-- Crear índices para optimizar las búsquedas cruzadas y filtrados por el campo 'activo'
CREATE NONCLUSTERED INDEX IX_Clientes_activo ON Clientes (activo, id) INCLUDE (nombre, contacto, dni);
CREATE NONCLUSTERED INDEX IX_Presupuestos_activo ON Presupuestos (activo, id_cliente) INCLUDE (descripcion, monto_total, mes_aviso);
CREATE NONCLUSTERED INDEX IX_Pagos_activo ON Pagos (activo, id_presupuesto) INCLUDE (monto_pagado, fecha_pago);
CREATE NONCLUSTERED INDEX IX_Anotaciones_activo ON Anotaciones (activo, id_cliente) INCLUDE (anotacion, fecha_registro);
GO

