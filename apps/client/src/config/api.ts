import { Platform } from 'react-native';
const DEFAULT_LOCAL_URL = Platform.OS === 'android' ? 'http://10.0.2.2:5150' : 'http://localhost:5150';
export const API_BASE_URL = (process.env.EXPO_PUBLIC_API_URL || DEFAULT_LOCAL_URL).replace(/\/+$/, '');
export const EMPRESA_ACTIVA_ID = process.env.EXPO_PUBLIC_EMPRESA_ID || '11111111-1111-1111-1111-111111111111';