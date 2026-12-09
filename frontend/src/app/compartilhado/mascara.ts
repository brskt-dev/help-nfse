import { Directive, ElementRef, forwardRef, inject, input } from '@angular/core';
import { AbstractControl, ControlValueAccessor, NG_VALUE_ACCESSOR, ValidationErrors } from '@angular/forms';

/**
 * Tipos de máscara. O valor do formulário é sempre o valor limpo (só dígitos, ou letras e dígitos no CPF/CNPJ);
 * a pontuação existe só na tela. O backend também limpa ao salvar.
 */
export type TipoMascara = 'documento' | 'telefone' | 'cep' | 'digitos' | 'tributacao-nacional' | 'nbs' | 'uf';

interface Regra {
  /** Remove o que não pertence ao campo. `colado` trata texto vindo da área de transferência. */
  limpar(v: string, colado?: boolean): string;
  formatar(bruto: string): string;
}

/** Aplica um padrão ("000.000-00") progressivamente: a pontuação só aparece antes de um caractere digitado. */
export function aplicarPadrao(bruto: string, padrao: string): string {
  let saida = '';
  let i = 0;
  for (const p of padrao) {
    if (i >= bruto.length) break;
    if (p === '0') saida += bruto[i++];
    else saida += p;
  }
  return saida + bruto.slice(i);
}

const digitos = (v: string) => v.replace(/\D/g, '');

const DOCUMENTO: Regra = {
  limpar(v, colado) {
    const alnum = v.replace(/[^0-9a-z]/gi, '').toUpperCase();
    // Texto colado com rótulo ("CNPJ: 11.222.333/0001-81"): fica só com os dígitos quando eles formam um CPF ou CNPJ.
    // Letras só são mantidas para o CNPJ alfanumérico.
    const d = digitos(v);
    if (colado && alnum !== d && (d.length === 11 || d.length === 14)) return d;
    return alnum.slice(0, 14);
  },
  formatar(b) {
    return b.length <= 11 && /^\d*$/.test(b) ? aplicarPadrao(b, '000.000.000-00') : aplicarPadrao(b, '00.000.000/0000-00');
  },
};

const TELEFONE: Regra = {
  limpar(v, colado) {
    let d = digitos(v);
    // "+55 11 98765-4321" colado: tira o código do país.
    if (colado && d.startsWith('55') && (d.length === 12 || d.length === 13)) d = d.slice(2);
    return d.slice(0, 11);
  },
  formatar(b) {
    return aplicarPadrao(b, b.length > 10 ? '(00) 00000-0000' : '(00) 0000-0000');
  },
};

function soDigitos(tamanho: number, padrao?: string): Regra {
  return {
    limpar: (v) => digitos(v).slice(0, tamanho),
    formatar: (b) => (padrao ? aplicarPadrao(b, padrao) : b),
  };
}

const UF: Regra = {
  limpar: (v) => v.replace(/[^a-z]/gi, '').toUpperCase().slice(0, 2),
  formatar: (b) => b,
};

function regra(tipo: TipoMascara, tamanhoMaximo: number): Regra {
  switch (tipo) {
    case 'documento':
      return DOCUMENTO;
    case 'telefone':
      return TELEFONE;
    case 'cep':
      return soDigitos(8, '00000-000');
    case 'tributacao-nacional':
      return soDigitos(6, '00.00.00');
    case 'nbs':
      return soDigitos(9, '0.0000.00.00');
    case 'uf':
      return UF;
    case 'digitos':
      return soDigitos(tamanhoMaximo > 0 ? tamanhoMaximo : 50);
  }
}

/** Formata um valor limpo para exibição (listas, resumos). */
export function formatarMascara(tipo: TipoMascara, valor: string | null | undefined): string {
  const r = regra(tipo, 0);
  return r.formatar(r.limpar(valor ?? ''));
}

/** Índice no texto formatado logo depois do n-ésimo caractere significativo (letra ou dígito). */
function posicao(formatado: string, n: number): number {
  if (n <= 0) return 0;
  let vistos = 0;
  for (let i = 0; i < formatado.length; i++) {
    if (/[0-9a-z]/i.test(formatado[i]) && ++vistos === n) return i + 1;
  }
  return formatado.length;
}

/**
 * Máscara para `<input formControlName>`: formata enquanto digita, aceita colar com pontuação ou rótulo
 * e entrega ao formulário o valor limpo.
 */
@Directive({
  selector: 'input[mascara]',
  providers: [{ provide: NG_VALUE_ACCESSOR, useExisting: forwardRef(() => Mascara), multi: true }],
  host: {
    autocomplete: 'off',
    '[attr.inputmode]': "mascara() === 'documento' || mascara() === 'uf' ? 'text' : mascara() === 'telefone' ? 'tel' : 'numeric'",
    '(input)': 'aoDigitar()',
    '(paste)': 'aoColar($event)',
    '(blur)': 'aoSair()',
  },
})
export class Mascara implements ControlValueAccessor {
  readonly mascara = input.required<TipoMascara>();
  private readonly el = inject<ElementRef<HTMLInputElement>>(ElementRef).nativeElement;
  private aoMudar: (v: string) => void = () => {};
  private aoTocar: () => void = () => {};

  private get regra(): Regra {
    return regra(this.mascara(), this.el.maxLength);
  }

  writeValue(v: unknown): void {
    const r = this.regra;
    this.el.value = r.formatar(r.limpar(v == null ? '' : String(v)));
  }

  registerOnChange(fn: (v: string) => void): void {
    this.aoMudar = fn;
  }

  registerOnTouched(fn: () => void): void {
    this.aoTocar = fn;
  }

  setDisabledState(desabilitado: boolean): void {
    this.el.disabled = desabilitado;
  }

  protected aoDigitar(): void {
    const r = this.regra;
    const el = this.el;
    const cursor = el.selectionStart ?? el.value.length;
    const antes = r.limpar(el.value.slice(0, cursor)).length;
    this.atualizar(r.limpar(el.value), antes);
  }

  protected aoColar(e: ClipboardEvent): void {
    const texto = e.clipboardData?.getData('text');
    if (texto == null) return;
    e.preventDefault();
    const r = this.regra;
    const el = this.el;
    const ini = el.selectionStart ?? el.value.length;
    const fim = el.selectionEnd ?? el.value.length;
    const antes = r.limpar(el.value.slice(0, ini));
    const depois = r.limpar(el.value.slice(fim));
    if (!antes && !depois) {
      // Campo vazio ou todo selecionado: o texto colado substitui tudo.
      const bruto = r.limpar(texto, true);
      this.atualizar(bruto, bruto.length);
      return;
    }
    const inserido = r.limpar(texto);
    const bruto = r.limpar(antes + inserido + depois);
    this.atualizar(bruto, Math.min(antes.length + inserido.length, bruto.length));
  }

  protected aoSair(): void {
    this.aoTocar();
  }

  private atualizar(bruto: string, cursor: number): void {
    const el = this.el;
    const formatado = this.regra.formatar(bruto);
    if (el.value !== formatado) el.value = formatado;
    if (document.activeElement === el) {
      const p = posicao(formatado, cursor);
      el.setSelectionRange(p, p);
    }
    this.aoMudar(bruto);
  }
}

/** Dígitos verificadores de CPF e CNPJ (inclusive o CNPJ alfanumérico), como no backend. */
export function documentoValido(valor: string | null | undefined): boolean {
  const d = (valor ?? '').replace(/[^0-9a-z]/gi, '').toUpperCase();
  const valorDe = (c: string) => c.charCodeAt(0) - 48;
  const dv = (base: string, pesos: number[]) => {
    const soma = pesos.reduce((s, p, i) => s + valorDe(base[i]) * p, 0);
    const resto = soma % 11;
    return resto < 2 ? 0 : 11 - resto;
  };
  if (new Set(d).size === 1) return false;
  if (d.length === 11) {
    if (!/^\d{11}$/.test(d)) return false;
    const p1 = [10, 9, 8, 7, 6, 5, 4, 3, 2];
    const p2 = [11, 10, 9, 8, 7, 6, 5, 4, 3, 2];
    return dv(d, p1) === valorDe(d[9]) && dv(d, p2) === valorDe(d[10]);
  }
  if (d.length === 14) {
    if (!/^[0-9A-Z]{12}\d{2}$/.test(d)) return false;
    const p1 = [5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2];
    const p2 = [6, 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2];
    return dv(d, p1) === valorDe(d[12]) && dv(d, p2) === valorDe(d[13]);
  }
  return false;
}

/** Validador: CPF ou CNPJ com dígitos verificadores corretos (vazio fica para o `required`). */
export function validarDocumento(c: AbstractControl): ValidationErrors | null {
  return !c.value || documentoValido(c.value) ? null : { documento: true };
}

/** Validador: CNPJ (só 14 posições) com dígitos verificadores corretos. */
export function validarCnpj(c: AbstractControl): ValidationErrors | null {
  if (!c.value) return null;
  const d = String(c.value).replace(/[^0-9a-z]/gi, '');
  return d.length === 14 && documentoValido(d) ? null : { documento: true };
}
