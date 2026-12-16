export interface TemaAyuda {
  titulo: string
  texto: string
}

export const temasAyuda: TemaAyuda[] = [
  {
    titulo: 'Dashboard',
    texto: 'Pantalla de inicio con un resumen general: cuántas propiedades hay disponibles, contratos vigentes, cobros pendientes del mes y alertas importantes, todo de un vistazo. Incluye gráficos (estado de las propiedades, ingresos de los últimos 12 meses) y tarjetas con proyecciones: comisión estimada de este mes y del que viene, cuotas por cobrar, y morosidad acumulada.',
  },
  {
    titulo: 'Propiedades',
    texto: 'Alta y gestión de cada inmueble: dirección, tipo (casa, depto, local...), operación (alquiler o venta), características (ambientes, dormitorios, cochera, pileta...), fotos y video, y su estado (disponible, alquilada, vendida, en mantenimiento). Se puede filtrar por propietario para ver todo lo que tiene una persona.',
  },
  {
    titulo: 'Propietarios / Inquilinos',
    texto: 'Fichas con sus datos de contacto, y las preferencias de qué avisos quieren recibir y por qué medio (email, WhatsApp o ambos).',
  },
  {
    titulo: 'Contratos',
    texto: 'Se generan a partir de una plantilla parametrizable: la inmobiliaria arma una vez el texto legal del contrato con variables (nombre, dirección, monto, fechas...) y el sistema completa esos datos automáticamente en cada contrato nuevo, generando el PDF listo para firmar. Soporta alquiler y venta, con cláusulas propias por contrato si hace falta.',
  },
  {
    titulo: 'Cobros y pagos',
    texto: 'Cada contrato genera sus cuotas automáticamente. Al crear el contrato se puede elegir si la primera cuota arranca ese mismo mes o el mes siguiente — útil cuando el inquilino entra pasado el día de vencimiento habitual, para que la primera cuota no quede mal calculada. Al registrar un cobro, se emite el recibo en PDF y se avisa por email/WhatsApp. Si una cuota se paga tarde, el sistema calcula solo el interés por mora (usando la tasa oficial del Banco Central), sin que nadie tenga que calcular nada a mano.',
  },
  {
    titulo: 'Ajuste automático de cuotas',
    texto: 'Cuando un contrato tiene el ajuste automático activado, el valor de la cuota se actualiza solo, según el índice elegido: ICL (Índice para Contratos de Locación, del Banco Central, pensado específicamente para alquileres), UVA (Unidad de Valor Adquisitivo, también del Banco Central, sigue la inflación) o IPC (Índice de Precios al Consumidor, del INDEC, el índice de inflación oficial del país). El sistema trae esos valores automáticamente todos los días — no hay que cargar nada a mano. El ajuste se aplica solo cuando corresponde, según la periodicidad definida en el contrato (por ejemplo, cada 6 o 12 meses), calculando: nuevo valor = valor actual × (índice de hoy ÷ índice del último ajuste). Solo se actualizan las cuotas que todavía no se cobraron. Propietario e inquilino reciben el aviso automáticamente. También se puede aplicar un ajuste manual (por un % o un monto fijo) para los casos que no se manejan por índice.',
  },
  {
    titulo: 'Actualización automática de índices y tasas',
    texto: 'Para calcular ajustes de cuotas y punitorios por mora, el sistema usa valores oficiales que nadie tiene que cargar a mano: el ICL, la UVA y la tasa de mora (TIM) los publica el Banco Central (BCRA), y el IPC lo publica el INDEC. Cada vez que la aplicación arranca, revisa qué días le faltan y los trae todos de una vez, y después vuelve a revisar cada 24 horas. Por ejemplo: si el sistema estuvo apagado 10 días, al volver a encenderse no pierde nada — trae de una sola vez los valores de esos 10 días, así cualquier ajuste o mora que caiga en ese período se calcula con el dato correcto.',
  },
  {
    titulo: 'Liquidaciones',
    texto: 'Cuando un contrato tiene la inmobiliaria a cargo de administrar los cobros, cada vez que se cobra una cuota se calcula automáticamente cuánto le corresponde transferir al propietario (el cobro menos la comisión de gestión), y queda registrado cuándo y cómo se le pagó.',
  },
  {
    titulo: 'Comisiones de Agentes',
    texto: 'Lo que le corresponde cobrar al agente por haber cerrado un contrato — a diferencia de la Liquidación (que es recurrente, por cada cuota cobrada), esta comisión se calcula una sola vez, al activar el contrato. Se calcula como un porcentaje (el que tiene cargado en su ficha) sobre el total que cobra la inmobiliaria en esa operación. Desde esta pantalla se puede registrar cuándo se le pagó al agente, editar ese pago o deshacerlo si se cargó mal. El agente recibe un aviso automático por email y WhatsApp tanto cuando se le genera la comisión como cuando se le paga (configurable desde su ficha, igual que con propietarios e inquilinos).',
  },
  {
    titulo: 'Gastos',
    texto: 'Registro de gastos de una propiedad (reparaciones, expensas, etc.), asignados a quien corresponda pagarlos: propietario, inquilino o la inmobiliaria.',
  },
  {
    titulo: 'Tasaciones',
    texto: 'Gestión de las solicitudes de tasación que llegan, con seguimiento hasta que se resuelven. Cada solicitud define explícitamente la operación (alquiler o venta) y la moneda del valor tasado, para no dar nada por sentado. Una vez que una tasación queda Completada, aparecen los botones "Cargar propietario" y "Cargar propiedad", que abren el alta correspondiente ya precargada con los datos de la solicitud — solo falta revisar y confirmar, no se crea nada automáticamente.',
  },
  {
    titulo: 'Leads y Agenda',
    texto: 'Seguimiento de personas interesadas en alquilar o comprar, con historial de contacto y conversión a inquilino cuando cierran. La agenda organiza visitas y tareas pendientes.\n\nCuando llega un Lead sin un agente ya asignado (por ejemplo, desde una solicitud de tasación o de visita a una propiedad sin agente fijo), el sistema puede asignarle uno solo, sin que nadie tenga que elegir a mano. Se configura en Configuración → Reparto automático de Leads, con tres opciones: Manual (como hoy, elegís vos en cada Lead), Rotación simple (le va tocando por turno a cada agente activo) o Por carga de trabajo (se lo asigna al agente que menos Leads activos tenga en ese momento). Si la propiedad ya tiene un agente fijo, o cargás el Lead vos mismo eligiendo uno, esto no se aplica.',
  },
  {
    titulo: 'Agentes',
    texto: 'Gestión del equipo de ventas/alquileres — quién atiende qué propiedades y contratos.',
  },
  {
    titulo: 'Notificaciones automáticas',
    texto: 'El sistema avisa solo por email y WhatsApp ante los eventos importantes: nuevo contrato, cobro registrado, aumento de cuota, vencimiento próximo, cambio de estado del contrato, gasto a cargo, liquidación transferida, y comisión generada/pagada (al agente). Cada propietario, inquilino y agente elige qué avisos quiere recibir y por qué medio desde su propia ficha.',
  },
  {
    titulo: 'Autocompletar comprobante con Inteligencia Artificial',
    texto: 'Al cargar el pago de una liquidación, en vez de tipear los datos a mano, se puede sacar una foto del comprobante de transferencia y el sistema completa el monto, la fecha y demás datos automáticamente.',
  },
  {
    titulo: 'Bot de WhatsApp',
    texto: 'Cualquier persona interesada (no hace falta que esté registrada) puede escribirle al WhatsApp de la inmobiliaria preguntando, por ejemplo, "¿hay casas en alquiler con cochera?", y el sistema responde al instante con las propiedades disponibles que coinciden — las 24 horas, sin que nadie tenga que atender.\n\nAdemás, un inquilino o propietario ya registrado puede pedir por ese mismo WhatsApp acceso a su cuenta en cualquier momento, sin tener que llamar a la inmobiliaria. Para que funcione: cuando generás el link del portal por primera vez (botón "Copiar link del portal" en Inquilinos/Propietarios), el sistema también te muestra una clave de 6 dígitos — pasásela a esa persona junto con el link. De ahí en más, cuando le escriba esa clave al WhatsApp de la inmobiliaria, el sistema la reconoce por su número de teléfono y, si la clave coincide, le contesta al instante — a un inquilino le dice directamente cuánto debe y de qué cuota (o que está al día), y a un propietario le manda el link de su portal.\n\nSi en algún momento sospechás que esa clave se filtró, podés generar una nueva sin tocar el link: volvé a copiar el link de esa persona y, en el mismo cartel donde aparece la clave, usá la opción "¿Se filtró? Generar una clave nueva".',
  },
  {
    titulo: 'Portal de autoservicio',
    texto: 'Propietarios e inquilinos pueden consultar su estado de cuenta por su cuenta, sin necesidad de llamar a la inmobiliaria — se accede con un link único (sin usuario ni contraseña) que se genera desde la ficha de cada uno. El inquilino ve dos totales grandes (cuánto lleva pagado y cuánto le falta), la próxima cuota con el botón de pago online si está activado, y una bitácora con los movimientos reales que ya pasaron (cuotas pagadas y gastos a su cargo) — no lista todo el plan de cuotas futuras, solo lo que ya ocurrió. El propietario ve el detalle de sus liquidaciones, con cada transferencia recibida y gasto descontado.',
  },
  {
    titulo: 'Cobro online del alquiler (Mercado Pago)',
    texto: 'El inquilino puede pagar su cuota con tarjeta directamente desde el Portal de autoservicio, sin transferencias ni efectivo. Para activarlo, la inmobiliaria solo tiene que copiar su propio Access Token desde su cuenta de Mercado Pago (Tu negocio → Configuración → Credenciales) y pegarlo en Configuración → Cobro online. Una vez cargado, el botón "Pagar ahora" aparece solo en el Portal del inquilino. El dinero entra directo a la cuenta de Mercado Pago de la inmobiliaria — nunca pasa por el sistema. Cuando el inquilino paga, el sistema se entera solo y registra el cobro automáticamente, emitiendo el recibo igual que si lo hubiera cargado un empleado a mano.',
  },
  {
    titulo: 'Logs',
    texto: 'Registro de todo lo que hacen solos los procesos automáticos del sistema (traer los índices del Banco Central, enviar recordatorios de vencimiento, etc.), sin que nadie tenga que entrar a mirar nada técnico. Si algo sale bien, queda una línea informativa; si algo falla, queda marcado como error con el detalle — es el primer lugar para mirar si algo automático no se ve reflejado donde debería.',
  },
  {
    titulo: 'Auditoría',
    texto: 'Historial de quién hizo qué y cuándo, en cada cambio importante (altas, modificaciones, bajas) de propiedades, contratos, pagos, etc. — para poder reconstruir qué pasó ante cualquier duda.',
  },
  {
    titulo: 'Roles y permisos',
    texto: 'Cada persona entra con su propio usuario y contraseña, y el sistema le muestra solo lo que le corresponde según su rol: Administrador, Operador o Agente.',
  },
]
