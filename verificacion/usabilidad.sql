-- Datos ficticios para el Anexo D. Ejecutar tras el primer arranque de VetSur.
SET NOCOUNT ON;
SET XACT_ABORT ON;

IF DB_NAME() NOT LIKE N'VetSurUsabilidad%'
    THROW 50530, 'Selecciona un catalogo separado para la prueba de usabilidad.', 1;

INSERT dbo.Propietario (TipoDocumento, NumeroDocumento, Nombre, Celular, Direccion, Distrito, ConsentimientoUtc)
SELECT 1, ficha.Documento, ficha.Nombre, ficha.Celular, N'Calle Prueba 123', N'Chorrillos', SYSUTCDATETIME()
FROM (VALUES
    (N'00004001', N'Ana Prueba P01', N'900004001'),
    (N'00004002', N'Ana Prueba P02', N'900004002'),
    (N'00004003', N'Ana Prueba P03', N'900004003')
) AS ficha(Documento, Nombre, Celular)
WHERE NOT EXISTS (
    SELECT 1 FROM dbo.Propietario p WHERE p.TipoDocumento = 1 AND p.NumeroDocumento = ficha.Documento
);
