# 🔍 ANÁLISIS DE CONCURRENCIA Y SIMULTANEIDAD
## Capacidad para 40 Usuarios Concurrentes

---

## 📊 RESUMEN EJECUTIVO

**Estado Actual:** 🟡 **MODERADO** - La aplicación puede soportar 40 usuarios, pero requiere mejoras críticas.

**Riesgos Principales:**
- ⚠️ Sin manejo de concurrencia optimista (conflictos de edición)
- ⚠️ Sin timeouts configurados (consultas pueden colgarse)
- ⚠️ Sin estrategia de reintentos para deadlocks
- ⚠️ Múltiples `SaveChangesAsync` en transacciones (bloqueos innecesarios)

**Puntos Positivos:**
- ✅ DbContext por operación (patrón correcto)
- ✅ Uso de `AsNoTracking()` en consultas de solo lectura
- ✅ Transacciones explícitas en operaciones críticas
- ✅ Paginación implementada

---

## 🔴 PROBLEMAS CRÍTICOS PARA CONCURRENCIA

### 1. ❌ **SIN CONCURRENCIA OPTIMISTA**

**Ubicación:** `ViewModels/PredioFormViewModel.cs` - Métodos `GuardarAsync`, `ActualizarAsync`

**Problema:**
```csharp
// ActualizarAsync - Línea 1686
var rp = await ctx.RegistroProcesos
    .FirstOrDefaultAsync(x => x.IdRegistroProceso == id);
// ... modifica datos ...
await ctx.SaveChangesAsync();
```

**Riesgo:** 🔴 **CRÍTICO**
- Si 2 usuarios editan el mismo registro simultáneamente, el último guarda sobrescribe los cambios del primero
- No hay detección de conflictos de concurrencia
- Pérdida silenciosa de datos

**Impacto con 40 usuarios:**
- Alta probabilidad de conflictos cuando varios usuarios editan el mismo registro
- Datos inconsistentes o pérdida de información

**Solución:**
```csharp
// 1. Agregar columna RowVersion en tabla RegistroProceso
ALTER TABLE Postulacion.RegistroProceso 
ADD RowVersion ROWVERSION;

// 2. Agregar propiedad en modelo
public class RegistroProceso {
    [Timestamp]
    public byte[] RowVersion { get; set; }
}

// 3. Manejar conflictos en código
try {
    await ctx.SaveChangesAsync();
} catch (DbUpdateConcurrencyException ex) {
    var entry = ex.Entries.Single();
    var databaseValues = await entry.GetDatabaseValuesAsync();
    var clientValues = entry.CurrentValues;
    
    // Mostrar diferencias al usuario
    MessageBox.Show($"El registro fue modificado por otro usuario. " +
                   $"¿Desea sobrescribir los cambios?");
    // Implementar estrategia de resolución (último gana, merge, cancelar)
}
```

**Esfuerzo:** 2-3 días  
**Prioridad:** 🔴 **CRÍTICA**

---

### 2. ❌ **SIN TIMEOUTS CONFIGURADOS**

**Ubicación:** `Models/ViabilidadContext.cs:37`

**Problema:**
```csharp
optionsBuilder.UseSqlServer(cs);
// No hay CommandTimeout configurado
```

**Riesgo:** 🔴 **CRÍTICO**
- Consultas pueden colgarse indefinidamente
- Conexiones pueden quedar bloqueadas
- Con 40 usuarios, esto puede saturar el servidor rápidamente

**Impacto con 40 usuarios:**
- Si una consulta se cuelga, puede bloquear otras conexiones
- Agotamiento del pool de conexiones
- Aplicación no responde para múltiples usuarios

**Solución:**
```csharp
protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
{
    if (!optionsBuilder.IsConfigured)
    {
        var cs = ConnectionStringService.GetConnectionString();
        if (string.IsNullOrWhiteSpace(cs))
            throw new InvalidOperationException("No se encontró la cadena de conexión.");
        
        optionsBuilder.UseSqlServer(cs, options => 
        {
            // Timeout de 30 segundos para operaciones normales
            options.CommandTimeout(30);
            
            // Reintentos automáticos para errores transitorios
            options.EnableRetryOnFailure(
                maxRetryCount: 3,
                maxRetryDelay: TimeSpan.FromSeconds(5),
                errorNumbersToAdd: null);
        });
    }
}
```

**Esfuerzo:** 1-2 horas  
**Prioridad:** 🔴 **CRÍTICA**

---

### 3. ❌ **SIN ESTRATEGIA DE REINTENTOS PARA DEADLOCKS**

**Ubicación:** `ViewModels/PredioFormViewModel.cs` - Transacciones

**Problema:**
- Aunque se detectan deadlocks, no hay reintentos automáticos
- Si ocurre un deadlock, la operación falla y el usuario debe reintentar manualmente

**Riesgo:** 🟠 **ALTO**
- Con 40 usuarios, los deadlocks serán más frecuentes
- Usuarios experimentarán fallos aleatorios

**Solución:**
```csharp
// Instalar NuGet: Polly
// using Polly;

private async Task GuardarConReintentosAsync()
{
    var retryPolicy = Policy
        .Handle<SqlException>(ex => ex.Number == 1205) // Deadlock
        .Or<DbUpdateException>(ex => 
            ex.InnerException is SqlException sqlEx && sqlEx.Number == 1205)
        .WaitAndRetryAsync(
            retryCount: 3,
            sleepDurationProvider: retryAttempt => 
                TimeSpan.FromMilliseconds(100 * Math.Pow(2, retryAttempt)), // Backoff exponencial
            onRetry: (outcome, timespan, retryCount, context) =>
            {
                LogWarning($"Deadlock detectado. Reintento {retryCount}/3 en {timespan.TotalMilliseconds}ms");
            });

    await retryPolicy.ExecuteAsync(async () =>
    {
        await using var ctx = new ViabilidadContext();
        await using var tx = await ctx.Database.BeginTransactionAsync();
        try
        {
            // ... operaciones ...
            await ctx.SaveChangesAsync();
            await tx.CommitAsync();
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }
    });
}

```

**Esfuerzo:** 2-3 días  
**Prioridad:** 🟠 **ALTA**

---

### 4. ⚠️ **MÚLTIPLES SaveChangesAsync EN TRANSACCIONES**

**Ubicación:** `ViewModels/PredioFormViewModel.cs:1551, 1574, 1582, 1594, 1657`

**Problema:**
```csharp
await using var tx = await ctx.Database.BeginTransactionAsync();
ctx.RegistroProcesos.Add(rp);
await ctx.SaveChangesAsync(); // 1

ctx.EstudioTerrenos.Add(et);
await ctx.SaveChangesAsync(); // 2

// ... más SaveChangesAsync ...
await ctx.SaveChangesAsync(); // 5

await tx.CommitAsync();
```

**Riesgo:** 🟠 **ALTO**
- Cada `SaveChangesAsync` mantiene bloqueos más tiempo del necesario
- Con 40 usuarios, esto aumenta la probabilidad de bloqueos y deadlocks
- Degradación de rendimiento

**Solución:**
```csharp
// Agrupar operaciones relacionadas
await using var tx = await ctx.Database.BeginTransactionAsync();
try
{
    // Todas las operaciones
    ctx.RegistroProcesos.Add(rp);
    ctx.EstudioTerrenos.Add(et);
    foreach (var m in medidas)
        ctx.MedidaProcesals.Add(m);
    
    // UN SOLO SaveChangesAsync al final
    await ctx.SaveChangesAsync();
    
    await tx.CommitAsync();
}
catch
{
    await tx.RollbackAsync();
    throw;
}
```

**Esfuerzo:** 1 día  
**Prioridad:** 🟠 **ALTA**

---

## 🟡 PROBLEMAS MODERADOS

### 5. ⚠️ **POOL DE CONEXIONES NO OPTIMIZADO**

**Problema:**
- Entity Framework Core maneja el pooling automáticamente
- Sin configuración explícita, usa valores por defecto:
  - Max Pool Size: 100 (puede ser suficiente para 40 usuarios)
  - Min Pool Size: 0
  - Connection Timeout: 15 segundos

**Recomendación:**
```csharp
// En connection string o configuración
Server=...;Database=...;Max Pool Size=100;Min Pool Size=10;Connection Timeout=30;
```

**Esfuerzo:** 30 minutos  
**Prioridad:** 🟡 **MEDIA**

---

### 6. ⚠️ **CONSULTAS N+1 POTENCIALES**

**Ubicación:** `ViewModels/PredioFormViewModel.cs:1987-1995`

**Estado Actual:** ✅ Ya se usa `.Include()` correctamente en búsquedas

**Monitoreo necesario:**
- Verificar que todas las consultas usen `.Include()` cuando sea necesario
- Usar `AsNoTracking()` en consultas de solo lectura (ya implementado ✅)

**Prioridad:** 🟡 **BAJA** (ya está bien implementado)

---

### 7. ⚠️ **FALTA DE ÍNDICES EN BASE DE DATOS**

**Problema:**
- No se puede verificar desde el código, pero es crítico para rendimiento
- Índices faltantes causan bloqueos más largos y consultas lentas

**Recomendación:**
```sql
-- Verificar índices existentes
SELECT 
    t.name AS Tabla,
    i.name AS Indice,
    i.type_desc AS Tipo,
    i.is_unique AS EsUnico
FROM sys.tables t
INNER JOIN sys.indexes i ON t.object_id = i.object_id
WHERE t.schema_id = SCHEMA_ID('Postulacion')
ORDER BY t.name, i.name;

-- Índices recomendados (si no existen):
CREATE NONCLUSTERED INDEX IX_RegistroProceso_IdPostulacion 
ON Postulacion.RegistroProceso(IdPostulacion);

CREATE NONCLUSTERED INDEX IX_RegistroProceso_FMI 
ON Postulacion.RegistroProceso(FMI);

CREATE NONCLUSTERED INDEX IX_EstudioTerreno_IdRegistroProceso 
ON Postulacion.EstudioTerreno(IdRegistroProceso);

CREATE NONCLUSTERED INDEX IX_ConceptoFinal_IdRegistroProceso 
ON AnalisisJuridico.ConceptoFinal(IdRegistroProceso);
```

**Prioridad:** 🟡 **MEDIA-ALTA**

---

## ✅ ASPECTOS POSITIVOS

### 1. ✅ **DbContext por Operación**
- Cada operación crea su propio DbContext
- Patrón correcto para aplicaciones de escritorio con múltiples usuarios
- No hay contexto compartido entre operaciones

### 2. ✅ **Uso de AsNoTracking**
- Consultas de solo lectura usan `AsNoTracking()`
- Reduce overhead y bloqueos innecesarios

### 3. ✅ **Transacciones Explícitas**
- Operaciones críticas usan transacciones
- Garantiza consistencia de datos

### 4. ✅ **Paginación Implementada**
- Las búsquedas usan paginación
- Evita cargar demasiados datos en memoria

---

## 📈 CAPACIDAD ESTIMADA CON MEJORAS

### Escenario Actual (sin mejoras):
- **Usuarios simultáneos:** 10-15 usuarios (con problemas frecuentes)
- **Problemas esperados:**
  - Conflictos de edición (pérdida de datos)
  - Consultas que se cuelgan
  - Deadlocks frecuentes
  - Degradación de rendimiento

### Escenario con Mejoras Críticas:
- **Usuarios simultáneos:** 30-40 usuarios (estable)
- **Mejoras requeridas:**
  - ✅ Concurrencia optimista
  - ✅ Timeouts configurados
  - ✅ Reintentos para deadlocks
  - ✅ Optimización de transacciones

### Escenario Óptimo (con todas las mejoras):
- **Usuarios simultáneos:** 40-50 usuarios (sin problemas)
- **Mejoras adicionales:**
  - ✅ Índices optimizados en BD
  - ✅ Pool de conexiones ajustado
  - ✅ Caché de catálogos (opcional)
  - ✅ Monitoreo de rendimiento

---

## 🎯 PLAN DE ACCIÓN PRIORIZADO

### **FASE 1: CRÍTICO (ANTES de producción con 40 usuarios)**

**Semana 1:**
1. ✅ **Configurar timeouts** (2 horas)
   - Implementar `CommandTimeout` en `ViabilidadContext`
   - Agregar `EnableRetryOnFailure`

2. ✅ **Implementar concurrencia optimista** (2-3 días)
   - Agregar columna `RowVersion` en tablas críticas
   - Manejar `DbUpdateConcurrencyException`
   - UI para resolver conflictos

3. ✅ **Optimizar transacciones** (1 día)
   - Reducir múltiples `SaveChangesAsync` a uno solo
   - Agrupar operaciones relacionadas

**Resultado:** Capacidad para 20-30 usuarios estables

---

### **FASE 2: ALTO (Primeras 2 semanas en producción)**

**Semana 2-3:**
4. ✅ **Implementar reintentos para deadlocks** (2-3 días)
   - Usar Polly para política de reintentos
   - Backoff exponencial
   - Logging de reintentos

5. ✅ **Optimizar pool de conexiones** (1 hora)
   - Configurar `Max Pool Size` y `Min Pool Size`
   - Ajustar `Connection Timeout`

**Resultado:** Capacidad para 30-40 usuarios estables

---

### **FASE 3: OPTIMIZACIÓN (Mes 2)**

**Semana 4-8:**
6. ✅ **Revisar y optimizar índices** (1-2 días)
   - Analizar queries lentas
   - Crear índices faltantes
   - Eliminar índices no utilizados

7. ✅ **Implementar caché de catálogos** (opcional, 2-3 días)
   - Cachear catálogos que raramente cambian
   - Reducir carga en BD

8. ✅ **Monitoreo y métricas** (1 semana)
   - Implementar logging de rendimiento
   - Monitorear deadlocks y bloqueos
   - Dashboard de métricas

**Resultado:** Capacidad para 40-50 usuarios con excelente rendimiento

---

## 🔍 MONITOREO RECOMENDADO

### Métricas a Monitorear:

1. **Base de Datos:**
   - Deadlocks por minuto
   - Bloqueos activos
   - Tiempo promedio de consulta
   - Conexiones activas vs. pool máximo
   - Errores de timeout

2. **Aplicación:**
   - Conflictos de concurrencia (DbUpdateConcurrencyException)
   - Reintentos de deadlock
   - Tiempo de respuesta de operaciones
   - Memoria utilizada por instancia

3. **SQL Queries:**
```sql
-- Deadlocks en última hora
SELECT 
    COUNT(*) AS Deadlocks,
    MAX(event_time) AS UltimoDeadlock
FROM sys.dm_xe_database_session_events
WHERE event_name = 'xml_deadlock_report'
AND event_time > DATEADD(HOUR, -1, GETDATE());

-- Bloqueos activos
SELECT 
    session_id,
    blocking_session_id,
    wait_type,
    wait_time,
    command,
    DB_NAME(database_id) AS DatabaseName
FROM sys.dm_exec_requests
WHERE blocking_session_id <> 0;

-- Conexiones activas
SELECT 
    COUNT(*) AS ConexionesActivas,
    DB_NAME(dbid) AS DatabaseName
FROM sys.sysprocesses
WHERE dbid = DB_ID('ViabilidadJuridica')
GROUP BY dbid;
```

---

## ❓ PREGUNTAS PARA VALIDAR

1. **¿Cuántos usuarios estarán editando el mismo registro simultáneamente?**
   - Si es frecuente → Priorizar concurrencia optimista
   - Si es raro → Puede ser menos crítico

2. **¿Cuál es el tiempo promedio de una sesión de edición?**
   - Sesiones largas → Mayor probabilidad de conflictos
   - Sesiones cortas → Menor probabilidad

3. **¿Hay horarios pico donde todos trabajan simultáneamente?**
   - Horarios pico → Necesita todas las mejoras
   - Uso distribuido → Puede ser más flexible

4. **¿Cuál es la capacidad del servidor SQL Server?**
   - Servidor potente → Puede manejar más carga
   - Servidor limitado → Necesita más optimización

---

## 📝 CONCLUSIÓN

**Estado Actual:**
- 🟡 La aplicación **PODRÍA** manejar 40 usuarios, pero con problemas frecuentes
- Se requerirán mejoras críticas para un funcionamiento estable

**Recomendación:**
1. **ANTES de desplegar con 40 usuarios:** Implementar FASE 1 (timeouts, concurrencia optimista, optimización de transacciones)
2. **Primeras semanas:** Implementar FASE 2 (reintentos, pool optimizado)
3. **Optimización continua:** FASE 3 (índices, caché, monitoreo)

**Riesgo sin mejoras:** 🔴 **ALTO**
- Pérdida de datos por conflictos de concurrencia
- Aplicación no responde (consultas colgadas)
- Deadlocks frecuentes
- Experiencia de usuario muy negativa

**Con mejoras:** 🟢 **BAJO-MEDIO**
- Funcionamiento estable para 40 usuarios
- Recuperación automática de errores transitorios
- Mejor experiencia de usuario

---

## 🚀 SIGUIENTE PASO

**¿Con cuál mejora crítica quieres que empecemos?**
1. Configurar timeouts (rápido, impacto inmediato)
2. Implementar concurrencia optimista (crítico para datos)
3. Optimizar transacciones (mejora rendimiento)
4. Implementar reintentos (reduce fallos)


