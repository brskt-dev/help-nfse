import { deslocarMes, nomeMes } from './formato';

/**
 * Variáveis aceitas nos textos da nota (descrição e informações complementares).
 * Espelha ModeloDescricao.Aplicar no backend: o texto salvo guarda a variável e cada nota recebe o mês dela.
 * Escrita em MAIÚSCULAS ({MES_REFERENCIA}) gera o valor em maiúsculas (NOVEMBRO).
 */
export interface Variavel {
  token: string;
  grupo: 'servico' | 'emissao';
  nome: string;
}

export const VARIAVEIS: Variavel[] = [
  { token: 'mes_referencia', grupo: 'servico', nome: 'Nome do mês' },
  { token: 'mes_ano_referencia', grupo: 'servico', nome: 'Mês e ano' },
  { token: 'referencia', grupo: 'servico', nome: 'Mês/ano em números' },
  { token: 'mes', grupo: 'emissao', nome: 'Nome do mês' },
  { token: 'mes_ano', grupo: 'emissao', nome: 'Mês e ano' },
  { token: 'competencia', grupo: 'emissao', nome: 'Mês/ano em números' },
  { token: 'ano', grupo: 'emissao', nome: 'Ano' },
];

const MARCADOR =
  /\{(mes_ano_referencia|mes_referencia|referencia|competencia_anterior|competencia|mes_ano|mes_anterior|mes|ano)\}/gi;

export interface MesAno {
  ano: number;
  mes: number;
}

export interface Trecho {
  texto: string;
  /** Preenchido quando o trecho veio de uma variável. */
  variavel?: string;
}

function n2(x: number): string {
  return String(x).padStart(2, '0');
}

export function valorVariavel(token: string, emissao: MesAno, referencia: MesAno): string | null {
  const anterior = deslocarMes(emissao.ano, emissao.mes, -1);
  let v: string;
  switch (token.toLowerCase()) {
    case 'mes_referencia':
      v = nomeMes(referencia.mes);
      break;
    case 'mes_ano_referencia':
      v = `${nomeMes(referencia.mes)}/${referencia.ano}`;
      break;
    case 'referencia':
      v = `${n2(referencia.mes)}/${referencia.ano}`;
      break;
    case 'competencia':
      v = `${n2(emissao.mes)}/${emissao.ano}`;
      break;
    case 'mes_ano':
      v = `${nomeMes(emissao.mes)}/${emissao.ano}`;
      break;
    case 'mes':
      v = nomeMes(emissao.mes);
      break;
    case 'ano':
      v = String(emissao.ano);
      break;
    case 'mes_anterior':
      v = nomeMes(anterior.mes);
      break;
    case 'competencia_anterior':
      v = `${n2(anterior.mes)}/${anterior.ano}`;
      break;
    default:
      return null;
  }
  return token === token.toUpperCase() ? v.toLocaleUpperCase('pt-BR') : v;
}

/** Divide o texto em trechos, trocando as variáveis pelo valor do mês informado. */
export function aplicarVariaveis(modelo: string | null | undefined, emissao: MesAno, referencia: MesAno): Trecho[] {
  const texto = modelo ?? '';
  const trechos: Trecho[] = [];
  let ultimo = 0;
  for (const m of texto.matchAll(MARCADOR)) {
    const inicio = m.index ?? 0;
    if (inicio > ultimo) trechos.push({ texto: texto.slice(ultimo, inicio) });
    trechos.push({ texto: valorVariavel(m[1], emissao, referencia) ?? m[0], variavel: m[0] });
    ultimo = inicio + m[0].length;
  }
  if (ultimo < texto.length) trechos.push({ texto: texto.slice(ultimo) });
  return trechos;
}

export function textoComVariaveis(modelo: string | null | undefined, emissao: MesAno, referencia: MesAno): string {
  return aplicarVariaveis(modelo, emissao, referencia)
    .map((t) => t.texto)
    .join('');
}

export function temVariavel(texto: string | null | undefined): boolean {
  return !!texto && new RegExp(MARCADOR.source, 'i').test(texto);
}
