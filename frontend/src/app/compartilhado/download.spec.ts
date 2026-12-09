import { describe, expect, it } from 'vitest';
import { nomeDoCabecalho } from './download';

describe('nomeDoCabecalho', () => {
  it('prefere o nome UTF-8 (filename*) quando o nome tem acentos', () => {
    const cabecalho =
      'attachment; filename="NFS-e 132 - Joao.pdf"; filename*=UTF-8\'\'NFS-e%20132%20-%20Jo%C3%A3o%20Ltda.pdf';
    expect(nomeDoCabecalho(cabecalho)).toBe('NFS-e 132 - João Ltda.pdf');
  });

  it('usa o filename simples, com ou sem aspas', () => {
    expect(nomeDoCabecalho('attachment; filename="NFS-e emitidas 2026-11.zip"')).toBe(
      'NFS-e emitidas 2026-11.zip',
    );
    expect(nomeDoCabecalho('attachment; filename=nota.xml')).toBe('nota.xml');
  });

  it('sem cabeçalho, devolve null para usar o nome padrão', () => {
    expect(nomeDoCabecalho(null)).toBeNull();
    expect(nomeDoCabecalho('inline')).toBeNull();
  });
});
