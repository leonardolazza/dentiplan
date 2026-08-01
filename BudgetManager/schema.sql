-- Habilitar el soporte de claves foráneas en SQLite para garantizar la integridad referencial.
PRAGMA foreign_keys = ON;

-- Tabla de Clientes: Almacena la información de contacto básica de cada cliente.
CREATE TABLE IF NOT EXISTS Clientes (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    nombre TEXT NOT NULL,
    contacto TEXT NOT NULL
);

-- Tabla de Presupuestos: Almacena los presupuestos vinculados a un cliente.
-- id_cliente: Relación de clave foránea apuntando al id de la tabla Clientes.
-- descripcion: Detalle del trabajo/servicio a realizar.
-- monto_total: Monto original cotizado del presupuesto.
-- mes_aviso: Mes del año (1-12) en el que se debe notificar al cliente o verificar deudas pendientes.
CREATE TABLE IF NOT EXISTS Presupuestos (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    id_cliente INTEGER NOT NULL,
    descripcion TEXT NOT NULL,
    monto_total REAL NOT NULL,
    mes_aviso INTEGER NOT NULL CHECK (mes_aviso BETWEEN 1 AND 12),
    FOREIGN KEY (id_cliente) REFERENCES Clientes(id) ON DELETE CASCADE
);

-- Tabla de Pagos: Registra los pagos parciales o totales realizados a un presupuesto específico.
-- id_presupuesto: Relación de clave foránea apuntando al id de la tabla Presupuestos.
-- monto_pagado: Cantidad abonada en esta transacción.
-- fecha_pago: Fecha y hora en la que se efectuó el pago.
CREATE TABLE IF NOT EXISTS Pagos (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    id_presupuesto INTEGER NOT NULL,
    monto_pagado REAL NOT NULL,
    fecha_pago TEXT NOT NULL DEFAULT (datetime('now', 'localtime')),
    FOREIGN KEY (id_presupuesto) REFERENCES Presupuestos(id) ON DELETE CASCADE
);
