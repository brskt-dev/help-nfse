import { inject, Injectable } from '@angular/core';
import { MatSnackBar } from '@angular/material/snack-bar';
import { Api } from '../core/api';
import { mensagemErro } from '../core/formato';

/**
 * Nome do arquivo informado pelo servidor no cabeçalho Content-Disposition.
 * Prefere `filename*` (RFC 5987, UTF-8, usado quando o nome tem acentos) a `filename`.
 */
export function nomeDoCabecalho(cabecalho: string | null): string | null {
  if (!cabecalho) return null;
  const estendido = /filename\*\s*=\s*UTF-8''([^;]+)/i.exec(cabecalho);
  if (estendido) {
    try {
      return decodeURIComponent(estendido[1].trim());
    } catch {
      /* segue para o nome simples */
    }
  }
  const simples = /filename\s*=\s*("([^"]*)"|[^;]+)/i.exec(cabecalho);
  const nome = (simples?.[2] ?? simples?.[1])?.trim();
  return nome ? nome : null;
}

/** Baixa documentos pela API autenticada e entrega ao navegador como arquivo. */
@Injectable({ providedIn: 'root' })
export class Downloads {
  private readonly api = inject(Api);
  private readonly snack = inject(MatSnackBar);

  /** Resolve `true` quando o arquivo foi entregue ao navegador e `false` em caso de erro (já avisado ao usuário). */
  baixar(url: string, nomePadrao: string): Promise<boolean> {
    return new Promise((resolve) =>
      this.api.baixar(url).subscribe({
        next: (r) => {
          const link = document.createElement('a');
          link.href = URL.createObjectURL(r.body!);
          link.download = nomeDoCabecalho(r.headers.get('Content-Disposition')) ?? nomePadrao;
          link.click();
          setTimeout(() => URL.revokeObjectURL(link.href), 10000);
          resolve(true);
        },
        error: async (e) => {
          // Erros de blob chegam como Blob; tenta ler a mensagem.
          let msg = mensagemErro(e).titulo;
          try {
            const corpo = JSON.parse(await (e.error as Blob).text());
            msg = corpo.title ?? msg;
          } catch {
            /* mantém mensagem padrão */
          }
          this.snack.open(msg, 'Fechar');
          resolve(false);
        },
      }),
    );
  }
}
