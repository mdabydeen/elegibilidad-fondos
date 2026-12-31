# Cambios

Propietario y autor: Jorge Luis Saraiva Ruas ([@saraivaruas](https://github.com/saraivaruas)).

Formato basado en [Keep a Changelog](https://keepachangelog.com/es-ES/1.1.0/); versiones según [SemVer](https://semver.org/lang/es/).

## [Sin publicar]

### Agregado
- `ResultadoPrograma.BasesPosteriores`: avisa cuando una convocatoria empieza después de la revisión del programa, con la convocatoria y la región que lo activan, para «Cumple», «NoCumple» y «PorConfirmar» por igual y sin cambiar el veredicto. Las fechas entran como dato (`ConvocatoriaFechada`), desde `AvisosBases.DesdeSercotec`, `AvisosBases.DesdeFia` o guardadas por quien usa la biblioteca (#4).
- El catálogo rechaza al cargarse una fecha `abre` posterior a la revisión del programa (#4).
- `ConvocatoriasFia.Coincide`, el criterio con que `Resolver` reconoce la convocatoria de un programa, ahora público.

### Corregido
- Las claves y exclusiones con que se reconoce la convocatoria de un programa, en FIA y en Sercotec, se comparan por palabra completa. Antes se buscaban como parte del texto: `linea-3` reconocía `linea-30` y `crece` reconocía «crecer», y el programa podía salir «Abierta» con el enlace de otra convocatoria. En FIA ya no importan las tildes, igual que en Sercotec (#16).
- `MotorElegibilidad.DesdeJson` valida al cargar la ventana y los campos obligatorios, con `InvalidDataException` y el id del programa en el mensaje. Ventana: `tipo` dentro de `fechas`, `fia`, `externo` y `permanente`; `abre` y `cierra` en `yyyy-MM-dd` cuando vienen, y `abre <= cierra`. Obligatorios: `id` y `reglas` (la lista vacía sigue valiendo) del programa y, en cada regla, `id`, `fuente`, `texto` y `siFalla`; `ficha` y `ventana` siguen opcionales. Antes una apertura ilegible dejaba la ventana en «Abierta», un `tipo` mal escrito la dejaba siempre en «Desconocida», un programa sin `reglas` lanzaba `NullReferenceException` y un `id` nulo daba el mensaje «Programa repetido en el catálogo: .» (#15).
- Las fechas del catálogo (`revisado`, `abre`, `cierra`) se leen siempre como `yyyy-MM-dd` con cultura invariante, en un solo lugar. Antes dependían de la cultura del proceso: con `ar-SA` el catálogo no cargaba y con `th-TH` los 29 programas salían vencidos. Una fecha que no esté en ese formato (por ejemplo `03/04/2026`) hace fallar la carga del catálogo, en vez de leerse distinto según el equipo (#11).
- `ConvocatoriasFia.Parsear` ya no lanza una excepción por una fecha que no existe («31 de junio», «0 de junio»): esa fecha se lee como ilegible y el resto de la lista se conserva. También reconoce «setiembre» como septiembre; antes dejaba el inicio o el cierre sin fecha.
- `CalendarioSercotec`: una convocatoria abierta cuyo enlace de «Postular» se descarta (http, otro subdominio o sin botón) ya no desaparece del calendario. `Parsear` la conserva como abierta con `UrlPostular` vacío y `Resolver` informa «Abierta» sin ese enlace, con un texto que manda a confirmar en el sitio de Sercotec; antes, si había otras convocatorias legibles, decía «Fuera de plazo». El filtro de enlaces no cambia (#12).
- FIA reconoce el día de inicio o cierre aunque una etiqueta de formato separe sus cifras. Antes podía mostrar una convocatoria abierta antes de tiempo.
- `ConvocatoriasFia` reconoce la fecha y la hora de cierre aunque haya un espacio antes de los dos puntos en «CIERRE :».
- `ConvocatoriasFia` reconoce también la fecha de inicio aunque haya un espacio antes de los dos puntos en «INICIO :». Sin esto, una convocatoria con el cierre legible se mostraba abierta antes de abrir.
- La biblioteca ya no declara una empresa en sus metadatos: autor y derechos quedan como están (`13a0c9f`).
- `CalendarioSercotec.Parsear` ya no lanza una excepción cuando recibe una respuesta vacía: entrega una lista sin convocatorias.
- `CalendarioSercotec.Parsear` entiende la respuesta tal como la entrega la dirección del calendario (un JSON con el HTML en `data`); antes leía cero convocatorias. El HTML ya extraído se sigue aceptando.
- Un calendario de Sercotec sin ninguna convocatoria legible (página de mantención, formato cambiado) deja los programas en estado «desconocido»; antes los mostraba como «cerrados».
- Seguridad: el enlace de postulación de Sercotec debe ser de `sercotec.cl` o de un subdominio; antes se aceptaba cualquier dominio terminado en esas letras (por ejemplo `evilsercotec.cl`).
- Seguridad: lo mismo para FIA, cuyo enlace de postulación debe ser de `fia.cl` o de un subdominio; antes se aceptaba, por ejemplo, `sofia.cl`.
- `ConvocatoriasFia.Resolver`, con más de una convocatoria del mismo programa, ya no elige solo la de cierre más tardío (informaba «Próxima» aunque hubiera otra abierta hoy). Ahora elige la abierta hoy (si hay varias, la que cierra antes), después la próxima que abre antes y, si no hay ninguna, la que cerró más recientemente (#14).
- `ConvocatoriasFia` muestra la hora de cierre que dice la convocatoria (nueva propiedad `HoraCierre`) en vez de afirmar siempre «a las 15:00»; si el texto no dice la hora, no se muestra ninguna.
- `CalendarioSercotec.Resolver`, con varias convocatorias próximas del mismo programa, ya no informa la primera que aparece en el HTML: ordena por fecha de inicio (la misma lectura de `AvisosBases`, con o sin hora), deja al final las de fecha ilegible e informa la que abre antes en todo el país. Si otras regiones tienen fecha, el texto dice cuántas más (#17).

### Documentación
- CONTRIBUTING: se pide no dejar líneas de coautoría ni firmas de herramientas en los *commits* ni en la descripción del *pull request*; en el historial solo figuran personas como autoras (`82b5b31`).
- README: insignias bajo el título (Pruebas, Vigencia, Licencia MIT, .NET 8).
- README y flujo «Vigencia»: GitHub desactiva la alerta semanal tras 60 días sin actividad en el repositorio; se explica cómo reactivarla.
- README: salida real del ejemplo de uso.
- README: diagrama de cómo funciona el motor.
- README: invitación a colaborar, con enlaces a los issues para una primera contribución y a los que piden ayuda.

## [0.5.1] - 2026-10-22
### Documentación
- README: sección «Alcance real del proyecto» (software libre MIT, qué es, qué no es, límites conocidos y resumen en inglés), aclarando que es independiente, que orienta y no garantiza, y cómo se relaciona con Chile Emprende.
- Licencia: la nota de datos ahora nombra a todas las instituciones del catálogo.
- CONTRIBUTING y README: `main` está protegida y todo cambio se aprueba por *pull request*.

## [0.5.0] - 2026-10-22
### Agregado
- Validación del catálogo al cargarlo: campo de perfil desconocido (`Perfil.CamposConocidos`), programa o regla repetidos, operador desconocido y fecha de revisión inválida.
- `MotorElegibilidad.VersionCatalogo`: huella de 12 caracteres del contenido de `fondos.json`, estable entre sistemas operativos.
- `MotorElegibilidad.RevisionesPendientes(hoy, avisarDiasAntes)` y flujo semanal «Vigencia» en GitHub que avisa 30 días antes de que venza la revisión de un programa.
- `ResultadoPrograma.SinRequisitosMedibles` para los programas sin reglas.
- `CatalogoFondos.Compartido`: el catálogo cargado una sola vez por proceso (de solo lectura).
### Cambiado
- Reglas condicionadas (`cuando`) con lógica de tres valores de Kleene: con la condición desconocida, una regla que ya se cumple da «cumple» (antes quedaba «por confirmar»).
- El CI normal excluye la prueba de vigencia (depende de la fecha, no del código).

## [0.4.0] - 2026-10-21
### Agregado
- Catálogo ampliado de 20 a 29 programas, cada uno con ficha, enlace de postulación, plazo y reglas con su fuente oficial:
  - **FOSIS (3)**: Emprendamos (Básico y Avanzado), Emprendamos Semilla y Emprendamos Grupal (Región Metropolitana), con su plazo 2026 ya cerrado.
  - **ProChile (1)**: concursos de promoción de exportaciones (Silvoagropecuario, Industrias Creativas y Servicios).
  - **INDAP (2)**: Crédito de corto plazo y Programa de Desarrollo de Inversiones (PDI).
  - **Municipalidad de Providencia (2)**: Comunidad EmprendePRO y Hub Providencia (capacitación, asesoría y ferias; sin aporte en dinero) y Revive Barrio · Mujer Emprende + PRO (fondo concursable).
  - **GORE RM (1)**: HUB Metropolitano (talleres, asesorías, ruedas de negocios y espacios; sin aporte en dinero).
- Pruebas de los programas nuevos (entidades presentes, reglas de Emprendamos, programas sin reglas y plazos cerrados); 39 pruebas en total.
### Cambiado
- Los programas sin aporte en dinero no llevan reglas de elegibilidad: las páginas oficiales no declaran requisitos y no se inventan.

## [0.3.0] - 2026-10-19
### Agregado
- `PaginaOficial`: lee el texto oficial de la página de un programa de Sercotec o Corfo («¿Qué es?», «¿Quiénes pueden postular?», «Pasos de Postulación»…) para mostrarlo dentro de la aplicación; `Ficha.TextoOficialUrl` indica de dónde.
- `ConvocatoriasFia` entrega además el texto oficial por apartados (`Secciones`).
- `ConvocatoriasFia`: lee la API pública de FIA (`wp-json/wp/v2/convocatorias`) y obtiene el inicio, el último cierre y el enlace exacto de postulación.
### Cambiado
- Crédito Corfo MIPYME y Garantía Pro-Inversión apuntan al sitio oficial de Corfo (y su listado de intermediarios) en vez de ChileAtiende.
### Agregado
- `CalendarioSercotec`: lee el calendario oficial de Sercotec y resuelve el plazo de cada programa, con el enlace exacto de «Postular».
- `Ventana` por programa: permanente, por fechas o consultada a la fuente oficial (calendario de Sercotec), para marcar «postulación cerrada».
- Enlace oficial para postular en la ficha de cada programa (`Postulacion`), con nota sobre convocatorias regionales o cerradas.

## [0.2.0] - 2026-10-19
### Agregado
- Ficha de cada programa para mostrarla completa dentro de la plataforma: resumen, proceso, plazos, criterios de evaluación, gastos y notas, con su fuente. Fichas con criterios de evaluación: Sercotec (Semilla Emprende, Abeja, Pioneras, Crece, Crece Sostenible); el resto resume lo que informa la página oficial.

## [0.1.0] - 2026-10-19
### Agregado
- Motor determinista de elegibilidad con tres estados (cumple, no cumple, por confirmar), puntaje de afinidad, radar y «qué arreglo desbloquea más programas».
- Catálogo inicial de 20 programas: Sercotec (12), Corfo (4), ANID (1), FIA (1) y Google (2), cada regla con su fuente oficial y fecha de revisión.
- Reglas condicionadas (`cuando`) y validación del catálogo al cargarlo.
- 19 pruebas automáticas.
