SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET QUOTED_IDENTIFIER ON;
SET NUMERIC_ROUNDABORT OFF;
GO

CREATE TABLE [dbo].[Especie] (
    [Id] int NOT NULL IDENTITY,
    [Nombre] nvarchar(40) NOT NULL,
    CONSTRAINT [PK_Especie] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [dbo].[Propietario] (
    [Id] int NOT NULL IDENTITY,
    [TipoDocumento] int NOT NULL,
    [NumeroDocumento] nvarchar(12) NOT NULL,
    [Nombre] nvarchar(100) NOT NULL,
    [Celular] nvarchar(9) NOT NULL,
    [Correo] nvarchar(120) NULL,
    [Direccion] nvarchar(160) NOT NULL,
    [Distrito] nvarchar(40) NOT NULL,
    [ConsentimientoUtc] datetime2 NOT NULL,
    CONSTRAINT [PK_Propietario] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [dbo].[Usuario] (
    [Id] int NOT NULL IDENTITY,
    [NombreUsuario] nvarchar(32) NOT NULL,
    [Nombre] nvarchar(80) NOT NULL,
    [Hash] nvarchar(400) NOT NULL,
    [Rol] int NOT NULL,
    [Activo] bit NOT NULL,
    [IntentosFallidos] int NOT NULL,
    [BloqueadoHastaUtc] datetime2 NULL,
    [SelloSesion] uniqueidentifier NOT NULL,
    CONSTRAINT [PK_Usuario] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_Usuario_Rol] CHECK ([Rol] BETWEEN 1 AND 3)
);
GO


CREATE TABLE [dbo].[Raza] (
    [Id] int NOT NULL IDENTITY,
    [Nombre] nvarchar(60) NOT NULL,
    [EspecieId] int NOT NULL,
    CONSTRAINT [PK_Raza] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Raza_Especie_EspecieId] FOREIGN KEY ([EspecieId]) REFERENCES [dbo].[Especie] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [dbo].[Paciente] (
    [Id] int NOT NULL IDENTITY,
    [NumeroHistoria] int NOT NULL,
    [CodigoHistoria] nvarchar(12) NOT NULL,
    [Nombre] nvarchar(40) NOT NULL,
    [EspecieId] int NOT NULL,
    [RazaId] int NULL,
    [Sexo] int NOT NULL,
    [FechaNacimiento] date NULL,
    [PesoKg] decimal(6,2) NOT NULL,
    [Color] nvarchar(50) NULL,
    [Microchip] nvarchar(15) NULL,
    [Alergias] nvarchar(200) NULL,
    [Esterilizado] bit NOT NULL,
    [Estado] int NOT NULL,
    [PropietarioId] int NOT NULL,
    [FechaRegistroUtc] datetime2 NOT NULL,
    [FechaBajaUtc] datetime2 NULL,
    CONSTRAINT [PK_Paciente] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_Paciente_Peso] CHECK ([PesoKg] BETWEEN 0.05 AND 150),
    CONSTRAINT [FK_Paciente_Especie_EspecieId] FOREIGN KEY ([EspecieId]) REFERENCES [dbo].[Especie] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Paciente_Propietario_PropietarioId] FOREIGN KEY ([PropietarioId]) REFERENCES [dbo].[Propietario] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Paciente_Raza_RazaId] FOREIGN KEY ([RazaId]) REFERENCES [dbo].[Raza] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [dbo].[Cita] (
    [Id] int NOT NULL IDENTITY,
    [PacienteId] int NOT NULL,
    [VeterinarioId] int NOT NULL,
    [FechaHora] datetime2 NOT NULL,
    [CreadaUtc] datetime2 NOT NULL,
    [ConfirmadaUtc] datetime2 NULL,
    [CerradaUtc] datetime2 NULL,
    [Motivo] nvarchar(180) NOT NULL,
    [Estado] int NOT NULL,
    [CitaAnteriorId] int NULL,
    CONSTRAINT [PK_Cita] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Cita_Cita_CitaAnteriorId] FOREIGN KEY ([CitaAnteriorId]) REFERENCES [dbo].[Cita] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Cita_Paciente_PacienteId] FOREIGN KEY ([PacienteId]) REFERENCES [dbo].[Paciente] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Cita_Usuario_VeterinarioId] FOREIGN KEY ([VeterinarioId]) REFERENCES [dbo].[Usuario] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [dbo].[Vacunacion] (
    [Id] int NOT NULL IDENTITY,
    [PacienteId] int NOT NULL,
    [VeterinarioId] int NOT NULL,
    [Nombre] nvarchar(80) NOT NULL,
    [Lote] nvarchar(40) NOT NULL,
    [FechaAplicacion] date NOT NULL,
    [ProximaDosis] date NULL,
    [RefuerzoDeId] int NULL,
    CONSTRAINT [PK_Vacunacion] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_Vacunacion_Proxima] CHECK ([ProximaDosis] IS NULL OR [ProximaDosis] > [FechaAplicacion]),
    CONSTRAINT [FK_Vacunacion_Paciente_PacienteId] FOREIGN KEY ([PacienteId]) REFERENCES [dbo].[Paciente] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Vacunacion_Usuario_VeterinarioId] FOREIGN KEY ([VeterinarioId]) REFERENCES [dbo].[Usuario] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Vacunacion_Vacunacion_RefuerzoDeId] FOREIGN KEY ([RefuerzoDeId]) REFERENCES [dbo].[Vacunacion] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [dbo].[Atencion] (
    [Id] int NOT NULL IDENTITY,
    [PacienteId] int NOT NULL,
    [VeterinarioId] int NOT NULL,
    [CitaId] int NULL,
    [FechaUtc] datetime2 NOT NULL,
    [PesoKg] decimal(6,2) NOT NULL,
    [Temperatura] decimal(4,2) NOT NULL,
    [Anamnesis] nvarchar(1500) NOT NULL,
    [Diagnostico] nvarchar(1000) NOT NULL,
    [Tratamiento] nvarchar(1500) NOT NULL,
    [Observaciones] nvarchar(1500) NULL,
    CONSTRAINT [PK_Atencion] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_Atencion_Peso] CHECK ([PesoKg] BETWEEN 0.05 AND 150),
    CONSTRAINT [CK_Atencion_Temperatura] CHECK ([Temperatura] BETWEEN 35 AND 43),
    CONSTRAINT [FK_Atencion_Cita_CitaId] FOREIGN KEY ([CitaId]) REFERENCES [dbo].[Cita] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Atencion_Paciente_PacienteId] FOREIGN KEY ([PacienteId]) REFERENCES [dbo].[Paciente] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Atencion_Usuario_VeterinarioId] FOREIGN KEY ([VeterinarioId]) REFERENCES [dbo].[Usuario] ([Id]) ON DELETE NO ACTION
);
GO


CREATE UNIQUE INDEX [IX_Atencion_CitaId] ON [dbo].[Atencion] ([CitaId]) WHERE [CitaId] IS NOT NULL;
GO


CREATE INDEX [IX_Atencion_PacienteId] ON [dbo].[Atencion] ([PacienteId]);
GO


CREATE INDEX [IX_Atencion_VeterinarioId] ON [dbo].[Atencion] ([VeterinarioId]);
GO


CREATE UNIQUE INDEX [IX_Cita_CitaAnteriorId] ON [dbo].[Cita] ([CitaAnteriorId]) WHERE [CitaAnteriorId] IS NOT NULL;
GO


CREATE INDEX [IX_Cita_PacienteId_FechaHora] ON [dbo].[Cita] ([PacienteId], [FechaHora]);
GO


CREATE INDEX [IX_Cita_VeterinarioId_FechaHora] ON [dbo].[Cita] ([VeterinarioId], [FechaHora]);
GO


CREATE UNIQUE INDEX [IX_Especie_Nombre] ON [dbo].[Especie] ([Nombre]);
GO


CREATE UNIQUE INDEX [IX_Paciente_CodigoHistoria] ON [dbo].[Paciente] ([CodigoHistoria]);
GO


CREATE INDEX [IX_Paciente_EspecieId] ON [dbo].[Paciente] ([EspecieId]);
GO


CREATE UNIQUE INDEX [IX_Paciente_Microchip] ON [dbo].[Paciente] ([Microchip]) WHERE [Microchip] IS NOT NULL;
GO


CREATE UNIQUE INDEX [IX_Paciente_NumeroHistoria] ON [dbo].[Paciente] ([NumeroHistoria]);
GO


CREATE UNIQUE INDEX [IX_Paciente_PropietarioId_Nombre_EspecieId] ON [dbo].[Paciente] ([PropietarioId], [Nombre], [EspecieId]);
GO


CREATE INDEX [IX_Paciente_RazaId] ON [dbo].[Paciente] ([RazaId]);
GO


CREATE UNIQUE INDEX [IX_Propietario_TipoDocumento_NumeroDocumento] ON [dbo].[Propietario] ([TipoDocumento], [NumeroDocumento]);
GO


CREATE UNIQUE INDEX [IX_Raza_EspecieId_Nombre] ON [dbo].[Raza] ([EspecieId], [Nombre]);
GO


CREATE UNIQUE INDEX [IX_Usuario_NombreUsuario] ON [dbo].[Usuario] ([NombreUsuario]);
GO


CREATE INDEX [IX_Vacunacion_PacienteId] ON [dbo].[Vacunacion] ([PacienteId]);
GO


CREATE INDEX [IX_Vacunacion_ProximaDosis] ON [dbo].[Vacunacion] ([ProximaDosis]);
GO


CREATE UNIQUE INDEX [IX_Vacunacion_RefuerzoDeId] ON [dbo].[Vacunacion] ([RefuerzoDeId]) WHERE [RefuerzoDeId] IS NOT NULL;
GO


CREATE INDEX [IX_Vacunacion_VeterinarioId] ON [dbo].[Vacunacion] ([VeterinarioId]);
GO
