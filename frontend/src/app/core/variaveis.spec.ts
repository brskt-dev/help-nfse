import { describe, expect, it } from 'vitest';
import { aplicarVariaveis, temVariavel, textoComVariaveis } from './variaveis';

const dez = { ano: 2026, mes: 12 };
const nov = { ano: 2026, mes: 11 };
const jan = { ano: 2027, mes: 1 };

describe('variáveis do texto da nota', () => {
  it('troca as variáveis do mês do serviço e do mês de emissão', () => {
    expect(textoComVariaveis('Monitoramento — {mes_referencia}', dez, nov)).toBe('Monitoramento — novembro');
    expect(textoComVariaveis('{mes_ano_referencia} | {referencia}', dez, nov)).toBe('novembro/2026 | 11/2026');
    expect(textoComVariaveis('{mes} | {mes_ano} | {competencia} | {ano}', dez, nov)).toBe('dezembro | dezembro/2026 | 12/2026 | 2026');
  });

  it('gera maiúsculas quando a variável está em maiúsculas', () => {
    expect(textoComVariaveis('REF. {MES_REFERENCIA}', dez, nov)).toBe('REF. NOVEMBRO');
    expect(textoComVariaveis('{Mes_Referencia}', dez, nov)).toBe('novembro');
    expect(textoComVariaveis('{MES_ANO}', { ano: 2026, mes: 3 }, nov)).toBe('MARÇO/2026');
  });

  it('mantém as variáveis antigas de mês anterior, inclusive na virada do ano', () => {
    expect(textoComVariaveis('{mes_anterior} {competencia_anterior}', jan, dez)).toBe('dezembro 12/2026');
  });

  it('não altera chaves desconhecidas e marca os trechos trocados', () => {
    expect(textoComVariaveis('{cliente} {mes}', dez, nov)).toBe('{cliente} dezembro');
    expect(aplicarVariaveis('a {mes} b', dez, nov)).toEqual([
      { texto: 'a ' },
      { texto: 'dezembro', variavel: '{mes}' },
      { texto: ' b' },
    ]);
  });

  it('detecta se há variáveis', () => {
    expect(temVariavel('Serviço de {MES_REFERENCIA}')).toBe(true);
    expect(temVariavel('Serviço de outubro')).toBe(false);
    expect(temVariavel(null)).toBe(false);
  });
});
