# Script para obtener la ruta del archivo de log de errores
# Ejecutar desde PowerShell

$rutaBase = "C:\Users\andres.garciav\OneDrive - Agencia Nacional De Tierras - ANT\Documentos\Desarrollo App\AppPrediosDemo3"

# Buscar en las carpetas comunes donde se ejecuta la aplicación
$rutas = @(
    "$rutaBase\bin\Debug\net8.0-windows\errores.log",
    "$rutaBase\bin\Release\net8.0-windows\errores.log",
    "$rutaBase\publish\errores.log",
    "$rutaBase\errores.log"
)

Write-Host "Buscando archivo errores.log..." -ForegroundColor Yellow
Write-Host ""

foreach ($ruta in $rutas) {
    if (Test-Path $ruta) {
        Write-Host "✓ ARCHIVO ENCONTRADO:" -ForegroundColor Green
        Write-Host $ruta -ForegroundColor Cyan
        Write-Host ""
        Write-Host "¿Desea abrir el archivo? (S/N): " -NoNewline
        $respuesta = Read-Host
        if ($respuesta -eq "S" -or $respuesta -eq "s") {
            notepad $ruta
        }
        break
    }
}

if (-not (Test-Path $ruta)) {
    Write-Host "✗ Archivo no encontrado aún." -ForegroundColor Red
    Write-Host ""
    Write-Host "El archivo se creará automáticamente cuando ocurra el primer error." -ForegroundColor Yellow
    Write-Host ""
    Write-Host "Rutas donde se buscará el archivo:" -ForegroundColor Yellow
    foreach ($ruta in $rutas) {
        Write-Host "  - $ruta" -ForegroundColor Gray
    }
    Write-Host ""
    Write-Host "Si ejecuta la aplicación desde Visual Studio, el archivo estará en:" -ForegroundColor Yellow
    Write-Host "  bin\Debug\net8.0-windows\errores.log" -ForegroundColor Cyan
    Write-Host ""
    Write-Host "Si ejecuta la aplicación publicada, el archivo estará en la misma carpeta que el .exe" -ForegroundColor Yellow
}

