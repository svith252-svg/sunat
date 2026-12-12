import { useCallback, useEffect, useState } from 'react';
import { ActivityIndicator, Pressable, ScrollView, StyleSheet, Text, TextInput, View } from 'react-native';
import { API_BASE_URL } from '../src/config/api';
import { facturacionApi } from '../src/services/facturacionApi';
import type { ComprobanteResponseDto, EstadoSistemaDto, SerieResponseDto, TipoComprobante } from '../src/types/facturacion';

export default function InicioScreen() {
  const [salud, setSalud] = useState<EstadoSistemaDto | null>(null);
  const [series, setSeries] = useState<SerieResponseDto[]>([]);
  const [comprobantes, setComprobantes] = useState<ComprobanteResponseDto[]>([]);
  const [cargando, setCargando] = useState(true);
  const [enviando, setEnviando] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [aviso, setAviso] = useState<string | null>(null);

  const [tipo, setTipo] = useState<TipoComprobante>('Boleta');
  const [documento, setDocumento] = useState('72345678');
  const [razonSocial, setRazonSocial] = useState('CLIENTE PRUEBA BETA');
  const [descripcion, setDescripcion] = useState('Producto de prueba MVP');
  const [precio, setPrecio] = useState('118.00');

  const cargarTodo = useCallback(async () => {
    setCargando(true);
    setError(null);
    try {
      const estado = await facturacionApi.obtenerEstadoSistema();
      setSalud(estado);
      if (estado.baseDatosConectada) {
        const [resSeries, resComprobantes] = await Promise.all([
          facturacionApi.listarSeries(),
          facturacionApi.listarComprobantes(),
        ]);
        setSeries(resSeries.items);
        setComprobantes(resComprobantes.items);
      }
    } catch (err: unknown) {
      setSalud(null);
      setError(err instanceof Error ? err.message : 'No se pudo conectar con la API.');
    } finally {
      setCargando(false);
    }
  }, []);

  useEffect(() => { void cargarTodo(); }, [cargarTodo]);

  const serieSugerida = series.find((s) => s.tipoComprobante === tipo)?.codigo ?? (tipo === 'Factura' ? 'F001' : 'B001');

  const manejarEmision = async () => {
    const monto = Number(precio);
    if (!Number.isFinite(monto) || monto <= 0) { setError('Ingresa un precio valido mayor a 0.'); return; }
    setEnviando(true); setError(null); setAviso(null);
    try {
      const nuevo = await facturacionApi.emitirComprobante({
        tipoComprobante: tipo, serie: serieSugerida, clienteDocumento: documento,
        clienteRazonSocial: razonSocial, moneda: 'PEN',
        items: [{ descripcion, cantidad: 1, precioUnitarioConIgv: monto }],
      });
      setAviso(`Comprobante ${nuevo.numeroCompleto} registrado (${nuevo.estado}).`);
      await cargarTodo();
    } catch (err: unknown) { setError(err instanceof Error ? err.message : 'Error al emitir.'); }
    finally { setEnviando(false); }
  };

  const manejarAnularBoleta = async (id: string, numero: string) => {
    setError(null); setAviso(null);
    try {
      await facturacionApi.anularBoleta(id, { motivo: 'Error en datos de prueba MVP' });
      setAviso(`Resumen Diario (RC estado 3) encolado para ${numero}.`);
      await cargarTodo();
    } catch (err: unknown) { setError(err instanceof Error ? err.message : 'Error al anular boleta.'); }
  };

  return (
    <ScrollView contentContainerStyle={styles.scroll}>
      <View style={styles.container}>
        <View style={styles.card}>
          <View style={styles.rowBetween}>
            <View style={styles.flexShrink}>
              <Text style={styles.title}>Estado de conexion Backend</Text>
              <Text style={styles.subtitle}>{API_BASE_URL}</Text>
            </View>
            <Pressable style={styles.secondaryBtn} onPress={() => void cargarTodo()}>
              <Text style={styles.secondaryBtnText}>Actualizar</Text>
            </Pressable>
          </View>
          {cargando ? <ActivityIndicator size="small" color="#1D4ED8" style={styles.spacer} /> : salud ? (
            <View style={styles.metaGrid}>
              <Text style={styles.metaItem}>API: {salud.estado}</Text>
              <Text style={styles.metaItem}>SQL Server: {salud.baseDatosConectada ? 'Conectado' : 'Sin conexion'}</Text>
              <Text style={styles.metaItem}>Entorno: {salud.entornoSunat}</Text>
              <Text style={styles.metaItem}>Series activas: {series.length}</Text>
            </View>
          ) : <Text style={styles.errorText}>Backend sin respuesta. Inicia la API en {API_BASE_URL}.</Text>}
        </View>

        {error ? <View style={styles.alertError}><Text style={styles.errorText}>{error}</Text></View> : null}
        {aviso ? <View style={styles.alertInfo}><Text style={styles.infoText}>{aviso}</Text></View> : null}

        <View style={styles.card}>
          <Text style={styles.title}>Emision rapida (MVP)</Text>
          <View style={styles.segmentRow}>
            {(['Boleta', 'Factura'] as const).map((opcion) => (
              <Pressable key={opcion} onPress={() => { setTipo(opcion); setDocumento(opcion === 'Factura' ? '20601234567' : '72345678'); }}
                style={[styles.segmentBtn, tipo === opcion && styles.segmentBtnActive]}>
                <Text style={[styles.segmentText, tipo === opcion && styles.segmentTextActive]}>
                  {opcion} ({opcion === 'Factura' ? 'F001' : 'B001'})
                </Text>
              </Pressable>
            ))}
          </View>
          <Text style={styles.label}>{tipo === 'Factura' ? 'RUC del cliente' : 'DNI del cliente'}</Text>
          <TextInput style={styles.input} value={documento} onChangeText={setDocumento} />
          <Text style={styles.label}>Razon social o nombre</Text>
          <TextInput style={styles.input} value={razonSocial} onChangeText={setRazonSocial} />
          <Text style={styles.label}>Concepto</Text>
          <TextInput style={styles.input} value={descripcion} onChangeText={setDescripcion} />
          <Text style={styles.label}>Precio total con IGV (PEN)</Text>
          <TextInput style={styles.input} value={precio} onChangeText={setPrecio} keyboardType="decimal-pad" />
          <Pressable style={[styles.primaryBtn, enviando && styles.btnDisabled]} disabled={enviando || !salud?.baseDatosConectada} onPress={() => void manejarEmision()}>
            <Text style={styles.primaryBtnText}>{enviando ? 'Emitiendo...' : `Emitir ${tipo} (${serieSugerida})`}</Text>
          </Pressable>
        </View>

        <View style={styles.card}>
          <Text style={styles.title}>Comprobantes emitidos ({comprobantes.length})</Text>
          {comprobantes.length === 0 ? <Text style={styles.subtitle}>Aun no hay comprobantes registrados.</Text> : comprobantes.map((c) => (
            <View key={c.id} style={styles.itemRow}>
              <View style={styles.flexShrink}>
                <Text style={styles.itemTitle}>{c.numeroCompleto} · {c.tipoComprobante}</Text>
                <Text style={styles.itemSub}>{c.clienteDocumento} — {c.clienteRazonSocial}</Text>
                <Text style={styles.itemSub}>Estado: {c.estado} | Total: {c.moneda} {c.total.toFixed(2)}</Text>
                {c.mensajeSunat ? <Text style={styles.itemNote}>{c.mensajeSunat}</Text> : null}
              </View>
              {c.tipoComprobante === 'Boleta' && c.estado !== 'Anulado' ? (
                <Pressable style={styles.dangerOutlineBtn} onPress={() => void manejarAnularBoleta(c.id, c.numeroCompleto)}>
                  <Text style={styles.dangerOutlineText}>Anular (RC)</Text>
                </Pressable>
              ) : null}
            </View>
          ))}
        </View>
      </View>
    </ScrollView>
  );
}

const styles = StyleSheet.create({
  scroll: { padding: 16, alignItems: 'center' },
  container: { width: '100%', maxWidth: 960, gap: 16 },
  card: { backgroundColor: '#FFFFFF', borderRadius: 10, borderWidth: 1, borderColor: '#E2E8F0', padding: 16, gap: 10 },
  rowBetween: { flexDirection: 'row', justifyContent: 'space-between', alignItems: 'center', gap: 12 },
  flexShrink: { flex: 1, flexShrink: 1 },
  title: { fontSize: 16, fontWeight: '600', color: '#0F172A' },
  subtitle: { fontSize: 13, color: '#475569' },
  spacer: { marginTop: 8, alignSelf: 'flex-start' },
  metaGrid: { flexDirection: 'row', flexWrap: 'wrap', gap: 12, marginTop: 4 },
  metaItem: { fontSize: 13, color: '#1E293B', backgroundColor: '#F1F5F9', paddingHorizontal: 10, paddingVertical: 6, borderRadius: 6 },
  segmentRow: { flexDirection: 'row', gap: 8 },
  segmentBtn: { flex: 1, borderWidth: 1, borderColor: '#CBD5E1', borderRadius: 8, paddingVertical: 10, alignItems: 'center', backgroundColor: '#FFFFFF' },
  segmentBtnActive: { borderColor: '#1D4ED8', backgroundColor: '#EFF6FF' },
  segmentText: { fontSize: 13, fontWeight: '500', color: '#334155' },
  segmentTextActive: { color: '#1D4ED8', fontWeight: '600' },
  label: { fontSize: 13, fontWeight: '500', color: '#334155', marginTop: 4 },
  input: { borderWidth: 1, borderColor: '#CBD5E1', borderRadius: 8, paddingHorizontal: 12, paddingVertical: 10, fontSize: 14, color: '#0F172A', backgroundColor: '#FFFFFF' },
  primaryBtn: { marginTop: 8, backgroundColor: '#1D4ED8', borderRadius: 8, paddingVertical: 12, alignItems: 'center' },
  btnDisabled: { opacity: 0.5 },
  primaryBtnText: { color: '#FFFFFF', fontSize: 14, fontWeight: '600' },
  secondaryBtn: { borderWidth: 1, borderColor: '#CBD5E1', borderRadius: 8, paddingHorizontal: 12, paddingVertical: 8, backgroundColor: '#FFFFFF' },
  secondaryBtnText: { fontSize: 13, color: '#0F172A', fontWeight: '500' },
  alertError: { backgroundColor: '#FEF2F2', borderWidth: 1, borderColor: '#FECACA', borderRadius: 8, padding: 12 },
  errorText: { color: '#B91C1C', fontSize: 13 },
  alertInfo: { backgroundColor: '#EFF6FF', borderWidth: 1, borderColor: '#BFDBFE', borderRadius: 8, padding: 12 },
  infoText: { color: '#1E40AF', fontSize: 13 },
  itemRow: { borderTopWidth: 1, borderTopColor: '#E2E8F0', paddingTop: 12, flexDirection: 'row', justifyContent: 'space-between', alignItems: 'center', gap: 12 },
  itemTitle: { fontSize: 14, fontWeight: '600', color: '#0F172A' },
  itemSub: { fontSize: 13, color: '#475569', marginTop: 2 },
  itemNote: { fontSize: 12, color: '#64748B', marginTop: 4 },
  dangerOutlineBtn: { borderWidth: 1, borderColor: '#DC2626', borderRadius: 8, paddingHorizontal: 10, paddingVertical: 8 },
  dangerOutlineText: { color: '#DC2626', fontSize: 12, fontWeight: '600' },
});