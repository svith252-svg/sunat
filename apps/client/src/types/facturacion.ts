export type TipoComprobante = 'Factura' | 'Boleta';
export type EstadoComprobante = 'Borrador' | 'PendienteEnvio' | 'EnProceso' | 'Aceptado' | 'AceptadoConObservaciones' | 'Rechazado' | 'ErrorComunicacion' | 'Anulado';

export interface EstadoSistemaDto {
  estado: string; version: string; entornoSunat: string;
  baseDatosConectada: boolean; empresaActivaId: string; horaUtc: string;
}
export interface PaginaRespuesta<T> { items: T[]; pagina: number; tamanoPagina: number; totalRegistros: number; }
export interface SerieResponseDto {
  id: string; empresaId: string; tipoComprobante: TipoComprobante;
  codigo: string; ultimoCorrelativo: number; activa: boolean; creadoEn: string;
}
export interface ComprobanteDetalleInputDto { descripcion: string; cantidad: number; precioUnitarioConIgv: number; }
export interface CrearComprobanteDto {
  tipoComprobante: TipoComprobante; serie: string; clienteDocumento: string;
  clienteRazonSocial: string; moneda: string; items: ComprobanteDetalleInputDto[];
  tipoDocumentoCliente?: string;
}
export interface ComprobanteResponseDto {
  id: string; empresaId: string; tipoComprobante: TipoComprobante; serie: string;
  correlativo: number; numeroCompleto: string; tipoDocumentoCliente: string;
  clienteDocumento: string; clienteRazonSocial: string;
  moneda: string; subtotal: number; igv: number; total: number;
  estado: EstadoComprobante; mensajeSunat: string | null; creadoEn: string;
}
export interface AnularBoletaDto { motivo: string; }
