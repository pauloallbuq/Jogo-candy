import { clsx } from 'clsx';
import { forwardRef, useId, type InputHTMLAttributes, type TextareaHTMLAttributes } from 'react';

interface FieldProps {
  label: string;
  hint?: string;
  error?: string;
}

const fieldClass =
  'w-full rounded-xl border border-white/10 bg-ink-850 px-4 py-3 text-sm text-white placeholder:text-white/30 transition focus:border-brand-500 focus:outline-none focus:ring-2 focus:ring-brand-500/30';

export const Input = forwardRef<HTMLInputElement, InputHTMLAttributes<HTMLInputElement> & FieldProps>(
  ({ label, hint, error, className, id, ...rest }, ref) => {
    const autoId = useId();
    const inputId = id ?? autoId;
    return (
      <div className="space-y-1.5">
        <label htmlFor={inputId} className="block text-sm font-medium text-white/80">
          {label}
        </label>
        <input ref={ref} id={inputId} aria-invalid={Boolean(error)} className={clsx(fieldClass, error && 'border-red-500/60', className)} {...rest} />
        {error ? <p className="text-xs text-red-400">{error}</p> : hint ? <p className="text-xs text-white/40">{hint}</p> : null}
      </div>
    );
  },
);
Input.displayName = 'Input';

export function Textarea({ label, hint, error, className, id, ...rest }: TextareaHTMLAttributes<HTMLTextAreaElement> & FieldProps) {
  const autoId = useId();
  const inputId = id ?? autoId;
  return (
    <div className="space-y-1.5">
      <label htmlFor={inputId} className="block text-sm font-medium text-white/80">
        {label}
      </label>
      <textarea id={inputId} className={clsx(fieldClass, 'min-h-24 resize-y', className)} {...rest} />
      {error ? <p className="text-xs text-red-400">{error}</p> : hint ? <p className="text-xs text-white/40">{hint}</p> : null}
    </div>
  );
}
