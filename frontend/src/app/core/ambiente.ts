import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';

interface AmbienteResposta {
  simulacao: boolean;
  aviso: string;
}

/**
 * Tipo de ambiente de emissão (simulação ou homologação da NFS-e Nacional), lido uma vez de /api/ambiente,
 * que é público para a faixa do topo aparecer também na tela de login.
 */
@Injectable({ providedIn: 'root' })
export class Ambiente {
  private readonly http = inject(HttpClient);

  /** Até a resposta chegar, assume simulação (o caso mais restritivo para a interface). */
  readonly simulacao = signal(true);
  readonly aviso = signal('SEM VALIDADE FISCAL');

  constructor() {
    this.http.get<AmbienteResposta>('/api/ambiente').subscribe({
      next: (a) => {
        this.simulacao.set(a.simulacao);
        this.aviso.set(a.aviso);
      },
      error: () => {},
    });
  }
}
