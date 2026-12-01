import client from './client'
import type { ApiResponse } from '../types/api'

export interface ConfiguracionEmpresaDto {
  id: number
  nombreComercial: string
  razonSocial: string | null
  cuit: string | null
  condicionFiscal: string | null
  logoUrl: string | null
  slogan: string | null
  telefono: string | null
  whatsApp: string | null
  email: string | null
  sitioWeb: string | null
  direccion: string | null
  ciudad: string | null
  provincia: string | null
  codigoPostal: string | null
  pais: string | null
  instagram: string | null
  facebook: string | null
  twitter: string | null
  fechaActualizacion: string
  // SMTP
  emailHabilitado: boolean
  emailSmtpHost: string | null
  emailSmtpPuerto: number
  emailSmtpUsuario: string | null
  emailNombreRemitente: string | null
  estrategiaAsignacionLeads: number
  mercadoPagoConfigurado: boolean
}

export const ESTRATEGIAS_ASIGNACION_LEADS: Record<number, { label: string; descripcion: string }> = {
  1: { label: 'Manual', descripcion: 'Nadie se asigna solo — vos elegís el agente a mano en cada Lead.' },
  2: { label: 'Rotación simple', descripcion: 'Le va tocando por turno a cada agente activo, en orden.' },
  3: { label: 'Por carga de trabajo', descripcion: 'Se asigna al agente que menos Leads activos tenga en este momento.' },
}

export interface ConfiguracionPublicaDto {
  nombreComercial: string
  slogan: string | null
  telefono: string | null
  whatsApp: string | null
  email: string | null
  sitioWeb: string | null
  logoUrl: string | null
  instagram: string | null
  facebook: string | null
  twitter: string | null
  tenantSlug: string | null
}

export const getConfiguracionPublica = async () => {
  const res = await client.get<ApiResponse<ConfiguracionPublicaDto>>('/api/configuracion/publica')
  return res.data
}

export const getConfiguracion = async () => {
  const res = await client.get<ApiResponse<ConfiguracionEmpresaDto>>('/api/configuracion')
  return res.data
}

export interface UpdateConfiguracionRequest extends Omit<ConfiguracionEmpresaDto, 'id' | 'fechaActualizacion' | 'mercadoPagoConfigurado'> {
  emailSmtpPassword?: string
  mercadoPagoAccessToken?: string
}

export const updateConfiguracion = async (data: UpdateConfiguracionRequest) => {
  const res = await client.put<ApiResponse<ConfiguracionEmpresaDto>>('/api/configuracion', data)
  return res.data
}
