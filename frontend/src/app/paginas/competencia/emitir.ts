import { Component, inject, OnInit, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { Api } from '../../core/api';
import { brl, documento, mensagemErro } from '../../core/formato';
import { Lote, PreviaEmissao } from '../../core/modelos';

/**
 * Confirmação explícita: mostra quantidade, total e a lista exata que será enviada.
 * A chave de idempotência é gerada uma vez por abertura do diálogo; cliques repetidos não duplicam o pedido.
 */
@Component({
  selector: 'app-emitir',
  imports: [MatDialogModule, MatButtonModule, MatIconModule, MatProgressBarModule],
  template: `
    <header mat-dialog-title class="dlg-topo">
      <div class="titulos">
        <h2>Emitir notas prontas</h2>
        <p>Mês de emissão {{ data.rotulo }}. Confira a lista antes de confirmar.</p>
      </div>
      <button mat-icon-button class="fechar" (click)="ref.close()" [disabled]="enviando()" aria-label="Fechar"><mat-icon>close</mat-icon></button>
    </header>
    <mat-dialog-content>
      @if (!previa() && !erro().length) {
        <mat-progress-bar mode="indeterminate" />
      }
      @if (previa(); as p) {
        @if (p.simulacao) {
          <div class="aviso erro"><mat-icon>science</mat-icon> Simulação, sem validade fiscal: nenhuma nota real será emitida.</div>
        } @else {
          <div class="aviso alerta">
            <mat-icon>cloud_upload</mat-icon>
            <span>As notas serão enviadas à <strong>homologação da NFS-e Nacional</strong> (Produção Restrita), sem validade jurídica.</span>
          </div>
        }
        <div class="totais">
          <div>
            <span>Notas</span>
            <strong class="nums">{{ p.quantidade }}</strong>
          </div>
          <div>
            <span>Valor total</span>
            <strong class="nums">{{ brl(p.valorTotal) }}</strong>
          </div>
        </div>
        @if (p.bloqueios.length) {
          <div class="aviso alerta">
            <mat-icon>block</mat-icon>
            <div>
              <strong>Não é possível emitir</strong>
              <ul>
                @for (b of p.bloqueios; track b) {
                  <li>{{ b }}</li>
                }
              </ul>
            </div>
          </div>
        }
        @if (p.itens.length) {
          <ul class="lista">
            @for (i of p.itens; track i.id) {
              <li>
                <span class="quem">
                  {{ i.tomadorNome }}
                  <span class="fraco nums">{{ doc(i.tomadorDocumento) }}</span>
                </span>
                <span class="nums">{{ brl(i.valor) }}</span>
              </li>
            }
          </ul>
        }
        <p class="rodape">As notas são processadas no servidor, uma a uma; você pode fechar o navegador. Notas emitidas ficam bloqueadas para edição.</p>
      }
      @if (erro().length) {
        <div class="erros-form" role="alert">
          <mat-icon class="i-18">error</mat-icon>
          <ul>
            @for (e of erro(); track e) {
              <li>{{ e }}</li>
            }
          </ul>
        </div>
      }
    </mat-dialog-content>
    <mat-dialog-actions>
      <button mat-stroked-button (click)="ref.close()" [disabled]="enviando()">Cancelar</button>
      <button mat-flat-button (click)="confirmar()" [disabled]="!podeConfirmar()">
        <mat-icon>send</mat-icon>
        Emitir {{ previa()?.quantidade ?? 0 }} {{ previa()?.quantidade === 1 ? 'nota' : 'notas' }}
      </button>
    </mat-dialog-actions>
  `,
  styles: `
    mat-dialog-content {
      display: flex;
      flex-direction: column;
      gap: 16px;
    }
    .totais {
      display: grid;
      grid-template-columns: 1fr 1fr;
      border: 1px solid var(--borda);
      border-radius: var(--raio);
      div {
        display: flex;
        flex-direction: column;
        gap: 2px;
        padding: 12px 16px;
      }
      div + div {
        border-left: 1px solid var(--borda);
      }
      span {
        font-size: 12px;
        color: var(--texto-2);
      }
      strong {
        font-size: 22px;
        font-weight: 600;
        letter-spacing: -0.01em;
      }
    }
    .lista {
      list-style: none;
      margin: 0;
      padding: 0;
      max-height: 260px;
      overflow: auto;
      border: 1px solid var(--borda);
      border-radius: var(--raio);
      li {
        display: flex;
        justify-content: space-between;
        align-items: center;
        gap: 12px;
        padding: 8px 14px;
        font-size: 13px;
      }
      li + li {
        border-top: 1px solid #eef0f3;
      }
      .quem {
        display: flex;
        flex-direction: column;
        min-width: 0;
      }
      .fraco {
        font-size: 12px;
      }
    }
    .rodape {
      margin: 0;
      font-size: 12px;
      color: var(--texto-2);
    }
  `,
})
export class EmitirDialog implements OnInit {
  protected readonly data = inject<{ competenciaId: number; rotulo: string }>(MAT_DIALOG_DATA);
  protected readonly ref = inject(MatDialogRef<EmitirDialog, Lote | undefined>);
  private readonly api = inject(Api);
  private readonly chave = crypto.randomUUID();
  protected readonly previa = signal<PreviaEmissao | null>(null);
  protected readonly enviando = signal(false);
  protected readonly erro = signal<string[]>([]);
  protected readonly brl = brl;
  protected readonly doc = documento;

  ngOnInit(): void {
    this.api.previaEmissao(this.data.competenciaId).subscribe({
      next: (p) => this.previa.set(p),
      error: (e) => this.erro.set([mensagemErro(e).titulo]),
    });
  }

  protected podeConfirmar(): boolean {
    const p = this.previa();
    return !!p && p.quantidade > 0 && p.bloqueios.length === 0 && !this.enviando();
  }

  protected confirmar(): void {
    const p = this.previa();
    if (!p || this.enviando()) return;
    this.enviando.set(true);
    this.erro.set([]);
    this.api.solicitarEmissao(this.data.competenciaId, this.chave, p.itens.map((i) => i.id), p.valorTotal).subscribe({
      next: (lote) => this.ref.close(lote),
      error: (e) => {
        const m = mensagemErro(e);
        this.erro.set([m.titulo, ...m.erros]);
        this.enviando.set(false);
        // A lista pode ter mudado: recarrega a prévia para nova confirmação.
        this.api.previaEmissao(this.data.competenciaId).subscribe((np) => this.previa.set(np));
      },
    });
  }
}
