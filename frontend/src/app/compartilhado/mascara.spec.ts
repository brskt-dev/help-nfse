import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { describe, expect, it } from 'vitest';
import { aplicarPadrao, documentoValido, formatarMascara, Mascara, TipoMascara } from './mascara';

describe('formatação', () => {
  it('aplica o padrão aos poucos, sem pontuação sobrando no fim', () => {
    expect(aplicarPadrao('529', '000.000.000-00')).toBe('529');
    expect(aplicarPadrao('5299', '000.000.000-00')).toBe('529.9');
    expect(aplicarPadrao('52998224725', '000.000.000-00')).toBe('529.982.247-25');
  });

  it('formata CPF, CNPJ (inclusive alfanumérico), telefone, CEP e códigos', () => {
    expect(formatarMascara('documento', '52998224725')).toBe('529.982.247-25');
    expect(formatarMascara('documento', '11222333000181')).toBe('11.222.333/0001-81');
    expect(formatarMascara('documento', '12abc34501de35')).toBe('12.ABC.345/01DE-35');
    expect(formatarMascara('telefone', '1932101234')).toBe('(19) 3210-1234');
    expect(formatarMascara('telefone', '11987654321')).toBe('(11) 98765-4321');
    expect(formatarMascara('cep', '01310100')).toBe('01310-100');
    expect(formatarMascara('tributacao-nacional', '010701')).toBe('01.07.01');
    expect(formatarMascara('nbs', '115013000')).toBe('1.1501.30.00');
  });

  it('valida os dígitos verificadores como o backend', () => {
    expect(documentoValido('529.982.247-25')).toBe(true);
    expect(documentoValido('52998224724')).toBe(false);
    expect(documentoValido('111.111.111-11')).toBe(false);
    expect(documentoValido('11.222.333/0001-81')).toBe(true);
    expect(documentoValido('11222333000182')).toBe(false);
    expect(documentoValido('12.ABC.345/01DE-35')).toBe(true);
    expect(documentoValido('12ABC34501DE34')).toBe(false);
    expect(documentoValido('123')).toBe(false);
  });
});

@Component({
  imports: [ReactiveFormsModule, Mascara],
  template: `<input [formControl]="controle" [mascara]="tipo" />`,
})
class Hospedeiro {
  tipo: TipoMascara = 'documento';
  readonly controle = new FormControl<string>('');
}

function montar(tipo: TipoMascara, valor = '') {
  const f = TestBed.createComponent(Hospedeiro);
  f.componentInstance.tipo = tipo;
  f.componentInstance.controle.setValue(valor);
  f.detectChanges();
  const input = f.nativeElement.querySelector('input') as HTMLInputElement;
  return { f, input, controle: f.componentInstance.controle };
}

function colar(input: HTMLInputElement, texto: string) {
  input.focus();
  input.select();
  // O jsdom não tem DataTransfer: basta um evento com clipboardData.getData.
  const evento = new Event('paste', { bubbles: true, cancelable: true });
  Object.defineProperty(evento, 'clipboardData', { value: { getData: () => texto } });
  input.dispatchEvent(evento);
}

function digitar(input: HTMLInputElement, texto: string) {
  input.focus();
  for (const c of texto) {
    input.value += c;
    input.setSelectionRange(input.value.length, input.value.length);
    input.dispatchEvent(new Event('input', { bubbles: true }));
  }
}

describe('Mascara (diretiva)', () => {
  it('mostra o valor salvo formatado e entrega ao formulário o valor limpo', () => {
    const { input, controle } = montar('documento', '11222333000181');
    expect(input.value).toBe('11.222.333/0001-81');
    expect(controle.value).toBe('11222333000181');
  });

  it('formata enquanto digita', () => {
    const { input, controle } = montar('documento');
    digitar(input, '52998224725');
    expect(input.value).toBe('529.982.247-25');
    expect(controle.value).toBe('52998224725');
  });

  it('aceita colar com pontuação, espaços ou rótulo', () => {
    const { input, controle } = montar('documento');
    colar(input, '  CNPJ: 11.222.333/0001-81 ');
    expect(input.value).toBe('11.222.333/0001-81');
    expect(controle.value).toBe('11222333000181');
  });

  it('mantém letras do CNPJ alfanumérico colado', () => {
    const { input, controle } = montar('documento');
    colar(input, '12.abc.345/01de-35');
    expect(controle.value).toBe('12ABC34501DE35');
    expect(input.value).toBe('12.ABC.345/01DE-35');
  });

  it('tira o +55 do telefone colado', () => {
    const { input, controle } = montar('telefone');
    colar(input, '+55 (11) 98765-4321');
    expect(input.value).toBe('(11) 98765-4321');
    expect(controle.value).toBe('11987654321');
  });

  it('código colado com pontos vira só dígitos', () => {
    const { input, controle } = montar('nbs');
    colar(input, '1.1501.30.00');
    expect(controle.value).toBe('115013000');
    expect(input.value).toBe('1.1501.30.00');
  });
});
