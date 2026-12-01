import { useState, useEffect } from 'react'
import { useParams, useSearchParams } from 'react-router-dom'
import { Building2, AlertTriangle, CheckCircle2, Clock, CreditCard, Loader2, Wallet, AlertCircle, Wrench, Receipt } from 'lucide-react'
import { getPortalInquilino, crearPreferenciaPago, type PortalInquilinoDto } from '../../api/portal'

function formatMoneda(monto: number, moneda: string) {
  const fmt = monto.toLocaleString('es-AR', { minimumFractionDigits: 2, maximumFractionDigits: 2 })
  return moneda === 'USD' ? `U$S ${fmt}` : `$ ${fmt}`
}

function formatFecha(iso: string) {
  const utc = iso.endsWith('Z') ? iso : iso + 'Z'
  // timeZone: 'UTC' — estas fechas representan un día calendario (sin hora real), no un instante.
  // Sin esto, en Argentina (UTC-3) "2026-10-01T00:00:00Z" se mostraba como 30/09.
  return new Date(utc).toLocaleDateString('es-AR', { day: '2-digit', month: '2-digit', year: 'numeric', timeZone: 'UTC' })
}

function mesAnio(iso: string) {
  const utc = iso.endsWith('Z') ? iso : iso + 'Z'
  return new Date(utc).toLocaleDateString('es-AR', { month: 'long', year: 'numeric', timeZone: 'UTC' })
}

const ESTADO_BADGE: Record<string, string> = {
  Pendiente: 'bg-yellow-100 text-yellow-700',
  Pagado: 'bg-green-100 text-green-700',
  Atrasado: 'bg-red-100 text-red-700',
  Resuelto: 'bg-green-100 text-green-700',
}

export default function PortalInquilinoPage() {
  const { token } = useParams<{ token: string }>()
  const [searchParams] = useSearchParams()
  const [data, setData] = useState<PortalInquilinoDto | null>(null)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')
  const [pagando, setPagando] = useState(false)
  const [errorPago, setErrorPago] = useState('')
  const resultadoPago = searchParams.get('pago')

  useEffect(() => {
    if (!token) return
    getPortalInquilino(token)
      .then(res => { if (res.success) setData(res.data); else setError(res.message ?? 'Link inválido.') })
      .catch(() => setError('Link inválido o vencido.'))
      .finally(() => setLoading(false))
  }, [token])

  const pagarAhora = async (pagoId: number) => {
    if (!token) return
    setErrorPago('')
    setPagando(true)
    try {
      const retornoUrlBase = window.location.origin + window.location.pathname
      const res = await crearPreferenciaPago(token, pagoId, retornoUrlBase)
      if (res.success && res.data?.initPoint) {
        window.location.href = res.data.initPoint
      } else {
        setErrorPago(res.message ?? 'No se pudo iniciar el pago.')
        setPagando(false)
      }
    } catch {
      setErrorPago('No se pudo iniciar el pago. Probá de nuevo en unos minutos.')
      setPagando(false)
    }
  }

  if (loading) {
    return <div className="min-h-screen flex items-center justify-center text-gray-400">Cargando...</div>
  }

  if (error || !data) {
    return (
      <div className="min-h-screen flex items-center justify-center p-4">
        <div className="text-center max-w-sm">
          <AlertTriangle className="w-10 h-10 text-red-400 mx-auto mb-3" />
          <p className="text-gray-600">{error || 'No se pudo cargar la información.'}</p>
          <p className="text-sm text-gray-400 mt-2">Pedile a tu inmobiliaria que te comparta el link de nuevo.</p>
        </div>
      </div>
    )
  }

  // data.pagos viene ordenado del más reciente al más antiguo (para el histórico) — para "próxima
  // cuota" hay que buscar la Pendiente/Atrasada más CERCANA en el tiempo, no la primera de la lista.
  const proximaCuota = data.pagos
    .filter(p => p.estado === 'Pendiente' || p.estado === 'Atrasado')
    .sort((a, b) => new Date(a.periodo).getTime() - new Date(b.periodo).getTime())[0]
  const moneda = data.contrato?.moneda ?? 'ARS'

  // Totales: lo ya pagado (cuotas) vs. lo que falta (cuotas pendientes/atrasadas + punitorio + gastos
  // a cargo todavía no resueltos). No incluye cuotas futuras una por una en pantalla, solo el total.
  const totalPagado = data.pagos
    .filter(p => p.estado === 'Pagado')
    .reduce((acc, p) => acc + (p.montoPagado ?? p.montoEsperado), 0)
  const totalCuotasPendientes = data.pagos
    .filter(p => p.estado !== 'Pagado')
    .reduce((acc, p) => acc + p.montoEsperado + p.montoPunitorio, 0)
  const totalGastosPendientes = data.gastos
    .filter(g => g.estado !== 'Resuelto')
    .reduce((acc, g) => acc + g.monto, 0)
  const totalPendiente = totalCuotasPendientes + totalGastosPendientes

  // Bitácora: solo movimientos que YA pasaron (cuotas pagadas + gastos, sin importar su estado),
  // mezclados y ordenados del más reciente al más viejo — las cuotas futuras no entran acá, ya están
  // representadas en "Total pendiente" de arriba.
  type Movimiento = { tipo: 'pago' | 'gasto'; motivo: string; detalle?: string; monto: number; fecha: string; estado: string }
  const movimientos: Movimiento[] = [
    ...data.pagos.filter(p => p.estado === 'Pagado').map((p): Movimiento => ({
      tipo: 'pago',
      motivo: `Pago de cuota #${p.numeroCuota}`,
      detalle: mesAnio(p.periodo),
      monto: p.montoPagado ?? p.montoEsperado,
      fecha: p.fechaPago ?? p.periodo,
      estado: 'Pagado',
    })),
    ...data.gastos.map((g): Movimiento => ({
      tipo: 'gasto',
      motivo: g.categoria,
      detalle: g.descripcion ?? undefined,
      monto: g.monto,
      fecha: g.fecha,
      estado: g.estado,
    })),
  ].sort((a, b) => new Date(b.fecha).getTime() - new Date(a.fecha).getTime())

  // Cartel de confirmación al volver de Mercado Pago. Referencia la cuota puntual (por pagoId, que
  // viaja en la URL de retorno) en vez de un mensaje genérico — y distingue si el aviso de Mercado
  // Pago ya llegó (cuota ya Pagada acá) de si todavía está en camino (puede demorar unos minutos).
  const pagoIdResultado = Number(searchParams.get('pagoId'))
  const cuotaResultado = data.pagos.find(p => p.pagoId === pagoIdResultado)
  const mensajeResultado = (() => {
    if (!resultadoPago) return null
    if (resultadoPago === 'exito') {
      if (cuotaResultado?.estado === 'Pagado') {
        return { texto: `¡Listo! Tu pago de ${mesAnio(cuotaResultado.periodo)} por ${formatMoneda(cuotaResultado.montoPagado ?? cuotaResultado.montoEsperado, moneda)} quedó confirmado.`, clase: 'bg-green-50 border-green-200 text-green-700' }
      }
      return { texto: 'Mercado Pago aprobó tu pago. Puede demorar unos minutos en reflejarse acá — recargá la página en un rato para verlo confirmado.', clase: 'bg-green-50 border-green-200 text-green-700' }
    }
    if (resultadoPago === 'pendiente') {
      return { texto: 'Tu pago quedó pendiente de confirmación por Mercado Pago.', clase: 'bg-yellow-50 border-yellow-200 text-yellow-700' }
    }
    return { texto: 'No se pudo completar el pago. Podés intentar de nuevo.', clase: 'bg-red-50 border-red-200 text-red-700' }
  })()

  return (
    <div className="min-h-screen bg-gray-200">
      <div className="bg-blue-900 text-white px-4 py-5">
        <div className="max-w-lg mx-auto flex items-center gap-3">
          {data.logoUrl
            ? <img src={data.logoUrl} alt="" className="w-10 h-10 rounded-lg object-cover bg-white" />
            : <Building2 className="w-8 h-8 opacity-80" />}
          <div>
            <p className="font-semibold">{data.nombreEmpresa || 'Portal del inquilino'}</p>
            <p className="text-xs text-blue-200">Hola, {data.inquilinoNombre} {data.inquilinoApellido}</p>
          </div>
        </div>
      </div>

      <div className="max-w-lg mx-auto px-4 py-5 space-y-5">
        {mensajeResultado && (
          <div className={`rounded-2xl p-4 border text-sm ${mensajeResultado.clase}`}>
            {mensajeResultado.texto}
          </div>
        )}

        {!data.contrato ? (
          <div className="bg-white rounded-2xl border border-gray-100 p-6 text-center text-gray-400">
            No tenés un contrato vigente en este momento.
          </div>
        ) : (
          <>
            <div className="bg-white rounded-2xl border border-gray-100 shadow-sm p-5">
              <p className="text-xs text-gray-400">{data.contrato.codigo}</p>
              <p className="font-semibold text-gray-800">{data.contrato.propiedadDireccion}</p>
              <p className="text-sm text-gray-500 mt-1">Alquiler vigente: {formatMoneda(data.contrato.montoActual, moneda)}</p>
            </div>

            <div className="grid grid-cols-2 gap-3">
              <div className="bg-white rounded-2xl border border-gray-100 shadow-sm p-4">
                <div className="flex items-center gap-1.5 text-green-600 mb-1">
                  <Wallet className="w-3.5 h-3.5" />
                  <span className="text-xs font-semibold uppercase tracking-wide">Pagado</span>
                </div>
                <p className="text-lg font-bold text-gray-800">{formatMoneda(totalPagado, moneda)}</p>
              </div>
              <div className="bg-white rounded-2xl border border-gray-100 shadow-sm p-4">
                <div className="flex items-center gap-1.5 text-red-600 mb-1">
                  <AlertCircle className="w-3.5 h-3.5" />
                  <span className="text-xs font-semibold uppercase tracking-wide">Pendiente</span>
                </div>
                <p className="text-lg font-bold text-gray-800">{formatMoneda(totalPendiente, moneda)}</p>
              </div>
            </div>

            {proximaCuota ? (
              <div className={`rounded-2xl p-5 border ${proximaCuota.montoPunitorio > 0 ? 'bg-red-50 border-red-200' : 'bg-blue-50 border-blue-100'}`}>
                <p className="text-xs font-medium text-gray-500 uppercase tracking-wide mb-1">Próxima cuota — {mesAnio(proximaCuota.periodo)}</p>
                <p className="text-2xl font-bold text-gray-800">{formatMoneda(proximaCuota.montoEsperado, moneda)}</p>
                {proximaCuota.montoPunitorio > 0 && (
                  <div className="flex items-center gap-1.5 mt-2 text-red-700 text-sm">
                    <Clock className="w-4 h-4" />
                    <span>+ {formatMoneda(proximaCuota.montoPunitorio, moneda)} de interés por {proximaCuota.diasAtraso} días de atraso</span>
                  </div>
                )}
                {data.pagoOnlineDisponible && (
                  <div className="mt-3">
                    <button
                      type="button"
                      disabled={pagando}
                      onClick={() => pagarAhora(proximaCuota.pagoId)}
                      className="w-full flex items-center justify-center gap-2 bg-blue-900 hover:bg-blue-800 disabled:opacity-60 text-white text-sm font-semibold py-2.5 rounded-xl transition-colors"
                    >
                      {pagando ? <><Loader2 className="w-4 h-4 animate-spin" /> Redirigiendo a Mercado Pago...</>
                       : <><CreditCard className="w-4 h-4" /> Pagar ahora</>}
                    </button>
                    {errorPago && <p className="text-xs text-red-600 mt-2">{errorPago}</p>}
                  </div>
                )}
              </div>
            ) : (
              <div className="bg-green-50 border border-green-200 rounded-2xl p-5 flex items-center gap-2 text-green-700">
                <CheckCircle2 className="w-5 h-5 shrink-0" />
                <span className="text-sm font-medium">Estás al día con tus pagos.</span>
              </div>
            )}

            <div className="bg-white rounded-2xl border border-gray-100 shadow-sm overflow-hidden">
              <p className="px-5 pt-4 pb-2 text-xs font-semibold text-gray-400 uppercase tracking-wide flex items-center gap-1.5">
                <Receipt className="w-3.5 h-3.5" /> Bitácora de movimientos
              </p>
              {movimientos.length === 0 ? (
                <p className="px-5 pb-4 text-sm text-gray-400">Todavía no hay movimientos registrados.</p>
              ) : (
                <div className="divide-y divide-gray-50">
                  {movimientos.map((m, i) => (
                    <div key={i} className="px-5 py-3 flex items-center gap-3">
                      <div className={`w-8 h-8 rounded-full flex items-center justify-center shrink-0 ${m.tipo === 'pago' ? 'bg-green-100 text-green-600' : 'bg-orange-100 text-orange-600'}`}>
                        {m.tipo === 'pago' ? <CheckCircle2 className="w-4 h-4" /> : <Wrench className="w-4 h-4" />}
                      </div>
                      <div className="min-w-0 flex-1">
                        <p className="text-sm font-medium text-gray-700 truncate">{m.motivo}</p>
                        {m.detalle && <p className="text-xs text-gray-400 truncate capitalize">{m.detalle}</p>}
                        <p className="text-xs text-gray-400">{formatFecha(m.fecha)}</p>
                      </div>
                      <div className="text-right shrink-0">
                        <p className="text-sm font-semibold text-gray-800">{formatMoneda(m.monto, moneda)}</p>
                        <span className={`text-xs px-2 py-0.5 rounded-full font-medium ${ESTADO_BADGE[m.estado] ?? ''}`}>{m.estado}</span>
                      </div>
                    </div>
                  ))}
                </div>
              )}
            </div>
          </>
        )}

        <p className="text-center text-xs text-gray-300 pt-2">{data.nombreEmpresa}</p>
      </div>
    </div>
  )
}
