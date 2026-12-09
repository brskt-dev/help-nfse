import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { Api } from '../../core/api';
import { mensagemErro } from '../../core/formato';
import { ResumoDados } from '../../core/modelos';

/** Texto que o usuário digita para confirmar; o servidor confere o mesmo texto. */
export const TEXTO_CONFIRMACAO = 'APAGAR';

/** Confirma e executa a limpeza dos dados de teste. Fecha com o resumo do que foi apagado. */
@Component({
  selector: 'app-apagar-dados',
  imports: [FormsModule, MatDialogModule, MatButtonModule, MatIconModule],
  template: `
    <header mat-dialog-title class="dlg-topo">
      <div class="titulos">
        <h2>Apagar dados de teste</h2>
        <p>O emissor e os usuários são mantidos.</p>
      </div>
      <button mat-icon-button [mat-dialog-close]="undefined" class="fechar" aria-label="Fechar">
        <mat-icon>close</mat-icon>
      </button>
    </header>
    <mat-dialog-content>
      @if (resumo(); as r) {
        @if (vazio()) {
          <p class="texto">Não há dados para apagar.</p>
        } @else {
          <p class="texto">Serão apagados definitivamente:</p>
          <ul class="contagem">
            <li>
              <strong>{{ r.clientes }}</strong> {{ r.clientes === 1 ? 'cliente' : 'clientes' }}
            </li>
            <li>
              <strong>{{ r.servicos }}</strong> {{ r.servicos === 1 ? 'serviço' : 'serviços' }}
            </li>
            <li>
              <strong>{{ r.recorrencias }}</strong>
              {{ r.recorrencias === 1 ? 'recorrência' : 'recorrências' }}
            </li>
            <li>
              <strong>{{ r.meses }}</strong> {{ r.meses === 1 ? 'mês aberto' : 'meses abertos' }}
            </li>
            <li>
              <strong>{{ r.notas }}</strong> {{ r.notas === 1 ? 'nota' : 'notas' }}, com os XML e
              PDF
            </li>
            <li>
              <strong>{{ r.envios }}</strong>
              {{ r.envios === 1 ? 'registro de envio' : 'registros de envio' }}
            </li>
          </ul>
          <p class="texto">
            A numeração da DPS continua do número atual, para nenhum número já usado ser enviado de
            novo. Não há como desfazer.
          </p>
          <div class="campo">
            <label for="apg-confirmacao"
              >Digite <strong>{{ textoConfirmacao }}</strong> para confirmar</label
            >
            <input
              id="apg-confirmacao"
              autocomplete="off"
              [ngModel]="confirmacao()"
              (ngModelChange)="confirmacao.set($event)"
              (keydown.enter)="apagar()"
            />
          </div>
        }
      } @else if (!erro()) {
        <p class="texto">Carregando…</p>
      }
      @if (erro()) {
        <div class="erros-form" role="alert">
          <mat-icon class="i-18">error</mat-icon>
          <ul>
            <li>{{ erro() }}</li>
          </ul>
        </div>
      }
    </mat-dialog-content>
    <mat-dialog-actions>
      <button mat-stroked-button [mat-dialog-close]="undefined">Cancelar</button>
      <button mat-flat-button class="perigo" [disabled]="!podeApagar()" (click)="apagar()">
        <mat-icon>delete_forever</mat-icon> Apagar
      </button>
    </mat-dialog-actions>
  `,
  styles: `
    .texto {
      margin: 0 0 12px;
      color: var(--texto-2);
    }
    .contagem {
      margin: 0 0 16px;
      padding-left: 20px;
      line-height: 1.7;
    }
    .erros-form {
      margin-top: 12px;
    }
    .perigo {
      --mat-button-filled-container-color: var(--erro);
      --mat-button-filled-label-text-color: #fff;
    }
  `,
})
export class ApagarDadosDialog implements OnInit {
  private readonly api = inject(Api);
  private readonly ref = inject(MatDialogRef<ApagarDadosDialog, ResumoDados | undefined>);
  protected readonly textoConfirmacao = TEXTO_CONFIRMACAO;
  protected readonly resumo = signal<ResumoDados | null>(null);
  protected readonly confirmacao = signal('');
  protected readonly apagando = signal(false);
  protected readonly erro = signal<string | null>(null);

  protected readonly vazio = computed(() => {
    const r = this.resumo();
    return !!r && r.clientes + r.servicos + r.recorrencias + r.meses + r.notas + r.envios === 0;
  });
  protected readonly podeApagar = computed(
    () =>
      !!this.resumo() &&
      !this.vazio() &&
      !this.apagando() &&
      this.confirmacao().trim() === TEXTO_CONFIRMACAO,
  );

  ngOnInit(): void {
    this.api.resumoDados().subscribe({
      next: (r) => this.resumo.set(r),
      error: (err) => this.erro.set(mensagemErro(err).titulo),
    });
  }

  protected apagar(): void {
    if (!this.podeApagar()) return;
    this.apagando.set(true);
    this.erro.set(null);
    this.api.apagarDados(this.confirmacao().trim()).subscribe({
      next: (r) => this.ref.close(r),
      error: (err) => {
        this.erro.set(mensagemErro(err).titulo);
        this.apagando.set(false);
      },
    });
  }
}
