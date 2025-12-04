# Guía de Validación - Longitudes Máximas de Campos

Esta guía te ayudará a verificar que todas las validaciones de longitud funcionan correctamente en la aplicación.

## 📋 Checklist de Validación

### 1. Campos Obligatorios (RegistroProceso)

#### ✅ ID Postulación (máximo 30 caracteres)
- **Acción**: Click en "Nuevo" → Campo "ID"
- **Prueba 1**: Escribir exactamente 30 caracteres → ✅ Debe aceptar
- **Prueba 2**: Escribir 31 caracteres → ❌ Debe mostrar error: "Longitud máxima 30 caracteres."
- **Prueba 3**: Dejar vacío → ❌ Debe mostrar: "Campo obligatorio."
- **Verificar**: El borde del campo debe ponerse rojo cuando hay error

#### ✅ FMI (máximo 100 caracteres)
- **Acción**: Campo "FMI"
- **Prueba 1**: Escribir exactamente 100 caracteres → ✅ Debe aceptar
- **Prueba 2**: Escribir 101 caracteres → ❌ Debe mostrar: "Longitud máxima 100 caracteres."
- **Prueba 3**: Dejar vacío → ❌ Debe mostrar: "Campo obligatorio."

### 2. Campos Opcionales (RegistroProceso)

#### ✅ Número de Expediente (máximo 100 caracteres)
- **Acción**: Campo "Número de Expediente"
- **Prueba 1**: Dejar vacío → ✅ No debe mostrar error (es opcional)
- **Prueba 2**: Escribir 100 caracteres → ✅ Debe aceptar
- **Prueba 3**: Escribir 101 caracteres → ❌ Debe mostrar: "Longitud máxima 100 caracteres."

#### ✅ Dependencia (máximo 500 caracteres) ⚠️ IMPORTANTE
- **Acción**: Campo "Dependencia"
- **Prueba 1**: Dejar vacío → ✅ No debe mostrar error
- **Prueba 2**: Escribir 500 caracteres → ✅ Debe aceptar
- **Prueba 3**: Escribir 501 caracteres → ❌ Debe mostrar: "Longitud máxima 500 caracteres."
- **Nota**: Este campo fue corregido de 10 a 500 caracteres

#### ✅ Radicado Orfeo (máximo 50 caracteres)
- **Acción**: Campo "Radicado Orfeo"
- **Prueba 1**: Dejar vacío → ✅ No debe mostrar error
- **Prueba 2**: Escribir 50 caracteres → ✅ Debe aceptar
- **Prueba 3**: Escribir 51 caracteres → ❌ Debe mostrar: "Longitud máxima 50 caracteres."

### 3. Campos de Estudio de Terreno

#### ✅ Círculo Registral (máximo 100 caracteres)
- **Acción**: Campo "Círculo Registral"
- **Prueba**: Escribir 101 caracteres → ❌ Debe mostrar error

#### ✅ Tipo Persona Titular (máximo 50 caracteres)
- **Acción**: Campo "Tipo Persona Titular"
- **Prueba**: Escribir 51 caracteres → ❌ Debe mostrar error

#### ✅ Nombre Propietario (máximo 100 caracteres)
- **Acción**: Campo "Nombre Propietario"
- **Prueba**: Escribir 101 caracteres → ❌ Debe mostrar error

#### ✅ Apellido Propietario (máximo 100 caracteres)
- **Acción**: Campo "Apellido Propietario"
- **Prueba**: Escribir 101 caracteres → ❌ Debe mostrar error

#### ✅ Naturaleza Jurídica (máximo 100 caracteres)
- **Acción**: Campo "Análisis Naturaleza Última Tradición"
- **Prueba**: Escribir 101 caracteres → ❌ Debe mostrar error

#### ✅ Título Originario (máximo 100 caracteres)
- **Acción**: Campo "Título Originario"
- **Prueba**: Escribir 101 caracteres → ❌ Debe mostrar error

### 4. Campos de Concepto Final (Asignación)

#### ✅ Abogado Sustanciador Asignado (máximo 1000 caracteres) - OBLIGATORIO
- **Acción**: Campo "Abogado Sustanciador Asignado"
- **Prueba 1**: Dejar vacío → ❌ Debe mostrar: "Campo obligatorio."
- **Prueba 2**: Escribir 1000 caracteres → ✅ Debe aceptar
- **Prueba 3**: Escribir 1001 caracteres → ❌ Debe mostrar: "Longitud máxima 1000 caracteres."

#### ✅ Abogado Revisor Asignado (máximo 1000 caracteres) - OBLIGATORIO
- **Acción**: Campo "Abogado Revisor Asignado"
- **Prueba 1**: Dejar vacío → ❌ Debe mostrar: "Campo obligatorio."
- **Prueba 2**: Escribir 1000 caracteres → ✅ Debe aceptar
- **Prueba 3**: Escribir 1001 caracteres → ❌ Debe mostrar: "Longitud máxima 1000 caracteres."

#### ✅ Entrego Carpeta Soportes (máximo 10 caracteres)
- **Acción**: Campo "Entrego Carpeta Soportes" (ComboBox)
- **Prueba**: Si es texto libre, escribir 11 caracteres → ❌ Debe mostrar error

#### ✅ Estado Aprobación Coordinadora (máximo 100 caracteres)
- **Acción**: Campo "Estado Aprobación Coordinadora"
- **Prueba**: Escribir 101 caracteres → ❌ Debe mostrar error

### 5. Medidas Procesales (Pestaña "Gravámenes y Afectaciones")

#### ✅ Valor (máximo 10 caracteres)
- **Acción**: Ir a pestaña "Gravámenes y Afectaciones"
- **Prueba**: En cualquier medida (Hipoteca, Servidumbres, etc.), en el campo "Valor":
  - Seleccionar "SI", "NO" o "PENDIENTE" → ✅ Debe funcionar (estos valores son < 10)
  - Si es texto libre, escribir 11 caracteres → ❌ Debe mostrar error al intentar guardar

#### ✅ Anotación (máximo 4000 caracteres)
- **Acción**: Campo "Anotación" en cualquier medida procesal
- **Prueba 1**: Dejar vacío → ✅ No debe mostrar error
- **Prueba 2**: Escribir 4000 caracteres → ✅ Debe aceptar
- **Prueba 3**: Escribir 4001 caracteres → ❌ Al intentar guardar, debe mostrar mensaje de error

#### ✅ Tipo Clasificación (máximo 100 caracteres) - Solo RUPTA
- **Acción**: En la medida "RUPTA", campo "Tipo Clasificación"
- **Prueba**: Escribir 101 caracteres → ❌ Al intentar guardar, debe mostrar error

### 6. Validación del Botón Guardar

#### ✅ Bloqueo cuando hay errores de longitud
- **Acción**: Llenar todos los campos obligatorios correctamente, pero exceder longitud en algún campo
- **Prueba**: El botón "Guardar" debe estar **DESHABILITADO** (gris)
- **Verificar**: En la barra de estado (DebugInfo), debe mostrar que hay errores

#### ✅ Mensaje al intentar guardar con errores de medidas procesales
- **Acción**: Llenar todo correctamente, pero en "Medidas Procesales" exceder longitud
- **Prueba**: Al hacer click en "Guardar", debe aparecer un MessageBox con:
  - Título: "Validación de longitud"
  - Mensaje listando los campos de medidas procesales que exceden la longitud
  - El guardado debe **CANCELARSE**

## 🔍 Cómo Verificar Visualmente

### Indicadores de Error:
1. **Borde rojo** alrededor del campo con error
2. **Tooltip/Error** al pasar el mouse sobre el campo (si está implementado)
3. **Botón Guardar deshabilitado** cuando hay errores
4. **Barra de estado** (DebugInfo) mostrando "HasErrors= True"

### Validación en Tiempo Real:
- Los errores deben aparecer **inmediatamente** al escribir más caracteres de los permitidos
- No es necesario hacer click fuera del campo
- Los errores deben desaparecer cuando se corrige el valor

## 📝 Casos de Prueba Específicos Recomendados

### Caso 1: Validación Básica de Campo Obligatorio
```
1. Click en "Nuevo"
2. En campo "ID", escribir: "1234567890123456789012345678901" (31 caracteres)
3. Hacer click fuera del campo
4. ✅ Verificar: Borde rojo + mensaje "Longitud máxima 30 caracteres."
5. Borrar un carácter (30 caracteres)
6. ✅ Verificar: Error desaparece
```

### Caso 2: Validación de Campo Opcional
```
1. Click en "Nuevo"
2. Llenar campos obligatorios (ID, FMI, etc.)
3. En "Número de Expediente", escribir 101 caracteres
4. ✅ Verificar: Error aparece pero el campo no es obligatorio
5. Borrar el campo completamente
6. ✅ Verificar: Error desaparece (campo opcional)
```

### Caso 3: Validación de Medidas Procesales
```
1. Click en "Nuevo"
2. Llenar todos los campos obligatorios correctamente
3. Ir a pestaña "Gravámenes y Afectaciones"
4. En "Hipoteca" → "Anotación", escribir 4001 caracteres
5. Intentar guardar
6. ✅ Verificar: MessageBox con error específico de medidas procesales
7. ✅ Verificar: No se guarda el registro
```

### Caso 4: Validación Completa de Formulario
```
1. Click en "Nuevo"
2. Llenar todos los campos con valores válidos (dentro de los límites)
3. ✅ Verificar: Botón "Guardar" está habilitado
4. Exceder longitud en un campo opcional
5. ✅ Verificar: Botón "Guardar" se deshabilita
6. Corregir el error
7. ✅ Verificar: Botón "Guardar" se habilita nuevamente
```

## ⚠️ Campos que NO tienen límite (varchar(MAX))

Estos campos **NO** deben mostrar error de longitud:
- ✅ Concepto Actual de Viabilidad Jurídica
- ✅ Insumos Pendientes
- ✅ Observaciones Revisor
- ✅ Concepto (Concepto Previo)

## 📊 Resumen de Longitudes por Campo

| Campo | Longitud Máx | Obligatorio | Ubicación |
|-------|--------------|------------|-----------|
| ID Postulación | 30 | Sí | RegistroProceso |
| FMI | 100 | Sí | RegistroProceso |
| Número Expediente | 100 | No | RegistroProceso |
| Dependencia | 500 | No | RegistroProceso |
| Radicado Orfeo | 50 | No | RegistroProceso |
| Círculo Registral | 100 | No | EstudioTerreno |
| Tipo Persona Titular | 50 | No | EstudioTerreno |
| Nombre Propietario | 100 | No | EstudioTerreno |
| Apellido Propietario | 100 | No | EstudioTerreno |
| Naturaleza Jurídica | 100 | No | EstudioTerreno |
| Título Originario | 100 | No | EstudioTerreno |
| Abogado Sustanciador | 1000 | Sí | ConceptoFinal |
| Abogado Revisor | 1000 | Sí | ConceptoFinal |
| Entrego Carpeta | 10 | No | ConceptoFinal |
| Estado Aprobación | 100 | No | ConceptoFinal |
| Valor (Medida) | 10 | Sí* | MedidaProcesal |
| Anotación (Medida) | 4000 | No | MedidaProcesal |
| Tipo Clasificación | 100 | No | MedidaProcesal |

*Obligatorio solo si hay datos en la medida procesal

## 🐛 Qué Reportar si Encuentras Problemas

Si encuentras algún problema, reporta:
1. **Campo afectado**: Nombre exacto del campo
2. **Longitud probada**: Cuántos caracteres escribiste
3. **Comportamiento esperado**: Qué debería pasar
4. **Comportamiento real**: Qué pasó realmente
5. **Mensaje de error**: Si apareció algún mensaje, cuál fue
6. **Captura de pantalla**: Si es posible

## ✅ Checklist Final

- [ ] Todos los campos obligatorios validan longitud
- [ ] Todos los campos opcionales validan longitud (si tienen valor)
- [ ] Los mensajes de error son claros y consistentes
- [ ] El botón Guardar se deshabilita cuando hay errores
- [ ] Las medidas procesales validan correctamente
- [ ] Los campos varchar(MAX) NO muestran error de longitud
- [ ] La validación ocurre en tiempo real (al escribir)
- [ ] Los errores desaparecen al corregir el valor