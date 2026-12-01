import { useState, useEffect } from 'react'
import { Loader2, Save, Check, Eye, EyeOff } from 'lucide-react'
import DashboardLayout from '../../../components/layout/DashboardLayout'
import { getConfiguracion, updateConfiguracion, ESTRATEGIAS_ASIGNACION_LEADS, type UpdateConfiguracionRequest } from '../../../api/configuracion'

type FormData = UpdateConfiguracionRequest & { emailSmtpPassword: string; mercadoPagoAccessToken: string }

const formVacio: FormData = {
  nombreComercial: '', razonSocial: '', cuit: '', condicionFiscal: '',
  logoUrl: '', slogan: '', telefono: '', whatsApp: '', email: '',
  sitioWeb: '', direccion: '', ciudad: '', provincia: '', codigoPostal: '',
  pais: '', instagram: '', facebook: '', twitter: '',
  emailHabilitado: false, emailSmtpHost: '', emailSmtpPuerto: 587,
  emailSmtpUsuario: '', emailSmtpPassword: '', emailNombreRemitente: '',
  estrategiaAsignacionLeads: 1,
  mercadoPagoAccessToken: '',
}

const Input = ({ label, ...props }: { label: string } & React.InputHTMLAttributes<HTMLInputElement>) => (
  <div>
    <label className="block text-xs font-medium text-gray-600 mb-1">{label}</label>
    <input
      {...props}
      className="w-full border border-gray-200 rounded-lg px-3 py-2 text-sm text-gray-700 outline-none focus:ring-2 focus:ring-blue-900/20 focus:border-blue-900 transition"
    />
  </div>
)

const Seccion = ({ titulo, children }: { titulo: string; children: React.ReactNode }) => (
  <div className="bg-white rounded-2xl border border-gray-100 shadow-sm p-6">
    <h2 className="text-sm font-semibold text-gray-500 uppercase tracking-wider mb-4">{titulo}</h2>
    <div className="space-y-4">{children}</div>
  </div>
)

export default function ConfiguracionPage() {
  const [form, setForm] = useState<FormData>(formVacio)
  const [loading, setLoading] = useState(true)
  const [guardando, setGuardando] = useState(false)
  const [guardado, setGuardado] = useState(false)
  const [error, setError] = useState('')
  const [mostrarPassword, setMostrarPassword] = useState(false)
  const [tienePasswordGuardada, setTienePasswordGuardada] = useState(false)
  const [mostrarTokenMp, setMostrarTokenMp] = useState(false)
  const [tieneTokenMpGuardado, setTieneTokenMpGuardado] = useState(false)

  useEffect(() => {
    getConfiguracion().then(res => {
      if (res.success && res.data) {
        const d = res.data
        setTienePasswordGuardada(!!d.emailSmtpUsuario)
        setTieneTokenMpGuardado(d.mercadoPagoConfigurado)
        setForm({
          nombreComercial: d.nombreComercial ?? '',
          razonSocial: d.razonSocial ?? '',
          cuit: d.cuit ?? '',
          condicionFiscal: d.condicionFiscal ?? '',
          logoUrl: d.logoUrl ?? '',
          slogan: d.slogan ?? '',
          telefono: d.telefono ?? '',
          whatsApp: d.whatsApp ?? '',
          email: d.email ?? '',
          sitioWeb: d.sitioWeb ?? '',
          direccion: d.direccion ?? '',
          ciudad: d.ciudad ?? '',
          provincia: d.provincia ?? '',
          codigoPostal: d.codigoPostal ?? '',
          pais: d.pais ?? '',
          instagram: d.instagram ?? '',
          facebook: d.facebook ?? '',
          twitter: d.twitter ?? '',
          emailHabilitado: d.emailHabilitado ?? false,
          emailSmtpHost: d.emailSmtpHost ?? '',
          emailSmtpPuerto: d.emailSmtpPuerto || 587,
          emailSmtpUsuario: d.emailSmtpUsuario ?? '',
          emailSmtpPassword: '',
          emailNombreRemitente: d.emailNombreRemitente ?? '',
          estrategiaAsignacionLeads: d.estrategiaAsignacionLeads || 1,
          mercadoPagoAccessToken: '',
        })
      }
    }).catch(() => setError('No se pudo cargar la configuración.'))
    .finally(() => setLoading(false))
  }, [])

  const set = (campo: keyof FormData, valor: string | boolean | number) =>
    setForm(f => ({ ...f, [campo]: valor }))

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    if (!form.nombreComercial.trim()) { setError('El nombre comercial es requerido.'); return }
    setError('')
    setGuardando(true)
    try {
      const payload: UpdateConfiguracionRequest = { ...form }
      if (!payload.emailSmtpPassword) delete payload.emailSmtpPassword
      if (!payload.mercadoPagoAccessToken) delete payload.mercadoPagoAccessToken
      await updateConfiguracion(payload)
      setGuardado(true)
      setTienePasswordGuardada(!!form.emailSmtpUsuario)
      if (form.mercadoPagoAccessToken) setTieneTokenMpGuardado(true)
      setForm(f => ({ ...f, emailSmtpPassword: '', mercadoPagoAccessToken: '' }))
      setTimeout(() => setGuardado(false), 3000)
    } catch {
      setError('No se pudo guardar la configuración.')
    } finally {
      setGuardando(false)
    }
  }

  if (loading) return (
    <DashboardLayout titulo="Configuración de Empresa">
      <div className="flex items-center justify-center py-24 text-gray-400">Cargando...</div>
    </DashboardLayout>
  )

  return (
    <DashboardLayout titulo="Configuración de Empresa">
      <form onSubmit={handleSubmit}>
        <div className="space-y-6 max-w-3xl">

          {error && (
            <div className="bg-red-50 border border-red-200 text-red-700 px-4 py-3 rounded-xl text-sm">{error}</div>
          )}

          <Seccion titulo="Datos de la empresa">
            <Input label="Nombre comercial *" value={form.nombreComercial} onChange={e => set('nombreComercial', e.target.value)} placeholder="García Propiedades" required />
            <Input label="Razón social" value={form.razonSocial ?? ''} onChange={e => set('razonSocial', e.target.value)} placeholder="García Propiedades S.R.L." />
            <div className="grid grid-cols-2 gap-4">
              <Input label="CUIT" value={form.cuit ?? ''} onChange={e => set('cuit', e.target.value)} placeholder="20-12345678-3" />
              <Input label="Condición fiscal" value={form.condicionFiscal ?? ''} onChange={e => set('condicionFiscal', e.target.value)} placeholder="Responsable Inscripto" />
            </div>
            <Input label="Slogan" value={form.slogan ?? ''} onChange={e => set('slogan', e.target.value)} placeholder="Tu hogar, nuestra pasión" />
          </Seccion>

          <Seccion titulo="Contacto">
            <div className="grid grid-cols-2 gap-4">
              <Input label="Teléfono" value={form.telefono ?? ''} onChange={e => set('telefono', e.target.value)} placeholder="2664 123456" />
              <Input label="WhatsApp" value={form.whatsApp ?? ''} onChange={e => set('whatsApp', e.target.value)} placeholder="2664 123456" />
            </div>
            <Input label="Email" type="email" value={form.email ?? ''} onChange={e => set('email', e.target.value)} placeholder="contacto@empresa.com" />
            <Input label="Sitio web" value={form.sitioWeb ?? ''} onChange={e => set('sitioWeb', e.target.value)} placeholder="https://www.empresa.com" />
          </Seccion>

          <Seccion titulo="Ubicación">
            <Input label="Dirección" value={form.direccion ?? ''} onChange={e => set('direccion', e.target.value)} placeholder="Av. San Martín 456" />
            <div className="grid grid-cols-3 gap-4">
              <Input label="Ciudad" value={form.ciudad ?? ''} onChange={e => set('ciudad', e.target.value)} placeholder="San Luis" />
              <Input label="Provincia" value={form.provincia ?? ''} onChange={e => set('provincia', e.target.value)} placeholder="San Luis" />
              <Input label="Código postal" value={form.codigoPostal ?? ''} onChange={e => set('codigoPostal', e.target.value)} placeholder="5700" />
            </div>
            <Input label="País" value={form.pais ?? ''} onChange={e => set('pais', e.target.value)} placeholder="Argentina" />
          </Seccion>

          <Seccion titulo="Redes sociales">
            <div className="grid grid-cols-3 gap-4">
              <Input label="Instagram" value={form.instagram ?? ''} onChange={e => set('instagram', e.target.value)} placeholder="@empresa" />
              <Input label="Facebook" value={form.facebook ?? ''} onChange={e => set('facebook', e.target.value)} placeholder="empresa" />
              <Input label="Twitter / X" value={form.twitter ?? ''} onChange={e => set('twitter', e.target.value)} placeholder="@empresa" />
            </div>
          </Seccion>

          <Seccion titulo="Personalización">
            <Input label="URL del logo" value={form.logoUrl ?? ''} onChange={e => set('logoUrl', e.target.value)} placeholder="https://..." />
            {form.logoUrl && (
              <img src={form.logoUrl} alt="Logo" className="h-16 object-contain rounded-lg border border-gray-100 p-2" onError={e => (e.currentTarget.style.display = 'none')} />
            )}
          </Seccion>

          <Seccion titulo="Reparto automático de Leads">
            <p className="text-xs text-gray-500 -mt-2">
              Define cómo se asigna un agente a los Leads que llegan sin uno ya determinado (por ejemplo,
              "Solicitar visita" en una propiedad sin agente fijo, o los que se generan solos desde una
              Tasación). Si la propiedad ya tiene agente, o cargás el Lead a mano, esto no aplica.
            </p>
            <div className="space-y-2 pt-1">
              {Object.entries(ESTRATEGIAS_ASIGNACION_LEADS).map(([valor, info]) => (
                <label
                  key={valor}
                  className={`flex items-start gap-3 p-3 rounded-xl border cursor-pointer transition-colors ${
                    form.estrategiaAsignacionLeads === Number(valor)
                      ? 'border-blue-900 bg-blue-50/50'
                      : 'border-gray-200 hover:bg-gray-50'
                  }`}
                >
                  <input
                    type="radio"
                    name="estrategiaAsignacionLeads"
                    checked={form.estrategiaAsignacionLeads === Number(valor)}
                    onChange={() => set('estrategiaAsignacionLeads', Number(valor))}
                    className="mt-0.5"
                  />
                  <div>
                    <div className="text-sm font-medium text-gray-800">{info.label}</div>
                    <div className="text-xs text-gray-500">{info.descripcion}</div>
                  </div>
                </label>
              ))}
            </div>
          </Seccion>

          {/* Configuración de correo electrónico */}
          <Seccion titulo="Correo electrónico (SMTP)">
            <p className="text-xs text-gray-500 -mt-2">
              Configurá el servidor de correo para enviar notificaciones automáticas a propietarios, inquilinos y clientes.
            </p>

            {/* Toggle habilitado */}
            <div className="flex items-center gap-3 py-1">
              <button
                type="button"
                onClick={() => set('emailHabilitado', !form.emailHabilitado)}
                className={`relative inline-flex h-6 w-11 items-center rounded-full transition-colors ${
                  form.emailHabilitado ? 'bg-blue-600' : 'bg-gray-200'
                }`}
              >
                <span className={`inline-block h-4 w-4 transform rounded-full bg-white shadow transition-transform ${
                  form.emailHabilitado ? 'translate-x-6' : 'translate-x-1'
                }`} />
              </button>
              <span className="text-sm text-gray-700">
                {form.emailHabilitado ? 'Envío de emails habilitado' : 'Envío de emails deshabilitado'}
              </span>
            </div>

            {form.emailHabilitado && (
              <div className="space-y-4 pt-1">
                <div className="grid grid-cols-3 gap-4">
                  <div className="col-span-2">
                    <Input
                      label="Servidor SMTP"
                      value={form.emailSmtpHost ?? ''}
                      onChange={e => set('emailSmtpHost', e.target.value)}
                      placeholder="smtp.gmail.com"
                    />
                  </div>
                  <Input
                    label="Puerto"
                    type="number"
                    value={form.emailSmtpPuerto}
                    onChange={e => set('emailSmtpPuerto', parseInt(e.target.value) || 587)}
                    placeholder="587"
                  />
                </div>

                <Input
                  label="Usuario (email remitente)"
                  type="email"
                  value={form.emailSmtpUsuario ?? ''}
                  onChange={e => set('emailSmtpUsuario', e.target.value)}
                  placeholder="tu@gmail.com"
                />

                {/* Password con toggle visibilidad */}
                <div>
                  <label className="block text-xs font-medium text-gray-600 mb-1">
                    Contraseña / App Password
                    {tienePasswordGuardada && !form.emailSmtpPassword && (
                      <span className="ml-2 text-green-600 font-normal">● Configurada</span>
                    )}
                  </label>
                  <div className="relative">
                    <input
                      type={mostrarPassword ? 'text' : 'password'}
                      value={form.emailSmtpPassword}
                      onChange={e => set('emailSmtpPassword', e.target.value)}
                      placeholder={tienePasswordGuardada ? 'Dejá vacío para no cambiarla' : 'xxxx xxxx xxxx xxxx'}
                      className="w-full border border-gray-200 rounded-lg px-3 py-2 pr-10 text-sm text-gray-700 outline-none focus:ring-2 focus:ring-blue-900/20 focus:border-blue-900 transition"
                    />
                    <button
                      type="button"
                      onClick={() => setMostrarPassword(p => !p)}
                      className="absolute right-3 top-1/2 -translate-y-1/2 text-gray-400 hover:text-gray-600"
                    >
                      {mostrarPassword ? <EyeOff className="w-4 h-4" /> : <Eye className="w-4 h-4" />}
                    </button>
                  </div>
                  <p className="text-xs text-gray-400 mt-1">
                    Para Gmail: usá una <strong>Contraseña de aplicación</strong> (Google Account → Seguridad → Contraseñas de aplicación).
                  </p>
                </div>

                <Input
                  label="Nombre del remitente"
                  value={form.emailNombreRemitente ?? ''}
                  onChange={e => set('emailNombreRemitente', e.target.value)}
                  placeholder="Inmobiliaria del Sur"
                />
              </div>
            )}
          </Seccion>

          <Seccion titulo="Cobro online (Mercado Pago)">
            <p className="text-xs text-gray-500 -mt-2">
              Pegá tu propio Access Token de producción de Mercado Pago (Tu negocio → Configuración →
              Credenciales, en el panel de Mercado Pago) para que tus inquilinos puedan pagar la cuota
              desde el Portal de Autoservicio con un botón "Pagar ahora". La plata entra directo a TU
              cuenta de Mercado Pago, nunca pasa por nosotros.
            </p>
            <div>
              <label className="block text-xs font-medium text-gray-600 mb-1">
                Access Token
                {tieneTokenMpGuardado && !form.mercadoPagoAccessToken && (
                  <span className="ml-2 text-green-600 font-normal">● Configurado</span>
                )}
              </label>
              <div className="relative">
                <input
                  type={mostrarTokenMp ? 'text' : 'password'}
                  value={form.mercadoPagoAccessToken}
                  onChange={e => set('mercadoPagoAccessToken', e.target.value)}
                  placeholder={tieneTokenMpGuardado ? 'Dejá vacío para no cambiarlo' : 'APP_USR-xxxxxxxx-xxxxxx-xxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxx-xxxxxxxx'}
                  className="w-full border border-gray-200 rounded-lg px-3 py-2 pr-10 text-sm text-gray-700 outline-none focus:ring-2 focus:ring-blue-900/20 focus:border-blue-900 transition"
                />
                <button
                  type="button"
                  onClick={() => setMostrarTokenMp(p => !p)}
                  className="absolute right-3 top-1/2 -translate-y-1/2 text-gray-400 hover:text-gray-600"
                >
                  {mostrarTokenMp ? <EyeOff className="w-4 h-4" /> : <Eye className="w-4 h-4" />}
                </button>
              </div>
              <p className="text-xs text-gray-400 mt-1">
                Si lo dejás vacío, el botón "Pagar ahora" simplemente no se muestra en el Portal.
              </p>
            </div>
          </Seccion>

          <div className="flex justify-end">
            <button
              type="submit"
              disabled={guardando}
              className={`flex items-center gap-2 px-6 py-2.5 rounded-xl text-sm font-semibold transition-colors ${
                guardado
                  ? 'bg-green-600 text-white'
                  : 'bg-blue-900 hover:bg-blue-800 text-white disabled:opacity-60'
              }`}
            >
              {guardando ? <><Loader2 className="w-4 h-4 animate-spin" /> Guardando...</>
               : guardado ? <><Check className="w-4 h-4" /> Guardado</>
               : <><Save className="w-4 h-4" /> Guardar cambios</>}
            </button>
          </div>

        </div>
      </form>
    </DashboardLayout>
  )
}
