import { API_BASE_URL, EMPRESA_ACTIVA_ID } from '../config/api';
import type { AnularBoletaDto, ComprobanteResponseDto, CrearComprobanteDto, EstadoSistemaDto, PaginaRespuesta, SerieResponseDto } from '../types/facturacion';

async function apiRequest<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await fetch(`${API_BASE_URL}${path}`, {
    ...init,
    headers: { 'Content-Type': 'application/json', 'X-Empresa-Id': EMPRESA_ACTIVA_ID, ...(init?.headers ?? {}) },
  });
  if (!response.ok) {
    let mensaje = `Error HTTP ${response.status}`;
    try { const data = (await response.json()) as { mensaje?: string; title?: string }; mensaje = data.mensaje || data.title || mensaje; } catch {}
    throw new Error(mensaje);
  }
  return (await response.json()) as T;
}

export const facturacionApi = {
  obtenerEstadoSistema: () => apiRequest<EstadoSistemaDto>('/api/v1/sistema/salud'),
  listarSeries: (pagina = 1, tamanoPagina = 20) => apiRequest<PaginaRespuesta<SerieResponseDto>>(`/api/v1/series?pagina=${pagina}&tamanoPagina=${tamanoPagina}`),
  listarComprobantes: (pagina = 1, tamanoPagina = 20) => apiRequest<PaginaRespuesta<ComprobanteResponseDto>>(`/api/v1/comprobantes?pagina=${pagina}&tamanoPagina=${tamanoPagina}`),
  emitirComprobante: (payload: CrearComprobanteDto) => apiRequest<ComprobanteResponseDto>('/api/v1/comprobantes', { method: 'POST', body: JSON.stringify(payload) }),
  anularBoleta: (id: string, payload: AnularBoletaDto) => apiRequest<ComprobanteResponseDto>(`/api/v1/comprobantes/${id}/anular-boleta`, { method: 'POST', body: JSON.stringify(payload) }),
};