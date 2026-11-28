-- Evolución de un catálogo VetSur existente. Conéctate directamente a ese catálogo.
SET XACT_ABORT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    DECLARE @bloqueo int;
    EXEC @bloqueo = sys.sp_getapplock @Resource = N'VetSur:escrituras',
        @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000;
    IF @bloqueo < 0
        THROW 50002, 'VetSur: no se pudo bloquear el catalogo para actualizar el esquema.', 1;

    IF COL_LENGTH(N'dbo.Paciente', N'CodigoHistoria') IS NULL
        OR COL_LENGTH(N'dbo.Paciente', N'PropietarioId') IS NULL
        THROW 50003, 'VetSur: no se encontro la tabla de pacientes esperada.', 1;

    IF COL_LENGTH(N'dbo.Paciente', N'FechaBajaUtc') IS NULL
        ALTER TABLE dbo.Paciente ADD FechaBajaUtc datetime2 NULL;

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH;
