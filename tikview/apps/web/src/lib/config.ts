export const config = {
  supabaseUrl: import.meta.env.VITE_SUPABASE_URL as string | undefined,
  supabaseAnonKey: import.meta.env.VITE_SUPABASE_ANON_KEY as string | undefined,
  apiUrl: ((import.meta.env.VITE_API_URL as string | undefined) || '/api/v1').replace(/\/$/, ''),
};

export const isConfigured = Boolean(config.supabaseUrl && config.supabaseAnonKey);
