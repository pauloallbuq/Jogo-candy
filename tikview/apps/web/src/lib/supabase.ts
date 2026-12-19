import { createClient, type SupabaseClient } from '@supabase/supabase-js';
import { config, isConfigured } from './config';

/** Cliente Supabase (somente autenticação). Nulo se o .env não estiver configurado. */
export const supabase: SupabaseClient | null = isConfigured
  ? createClient(config.supabaseUrl!, config.supabaseAnonKey!, {
      auth: { persistSession: true, autoRefreshToken: true, detectSessionInUrl: true },
    })
  : null;
