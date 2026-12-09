import { Component, inject } from '@angular/core';
import { MAT_DIALOG_DATA, MatDialogModule } from '@angular/material/dialog';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { ResultadoLote } from '../core/modelos';

export interface DadosResultadoLote {
  titulo: string;
  resultado: ResultadoLote;
}

@Component({
  selector: 'app-resultado-lote',
  imports: [MatDialogModule, MatButtonModule, MatIconModule],
  template: `
    <header mat-dialog-title class="dlg-topo">
      <div class="titulos">
        <h2>{{ data.titulo }}</h2>
        <p>{{ data.resultado.sucessos }} {{ data.resultado.sucessos === 1 ? 'concluída' : 'concluídas' }} · {{ data.resultado.falhas }} sem alteração</p>
      </div>
      <button mat-icon-button mat-dialog-close class="fechar" aria-label="Fechar"><mat-icon>close</mat-icon></button>
    </header>
    <mat-dialog-content>
      <ul class="lista">
        @for (i of falhas; track i.id) {
          <li>
            <strong>{{ i.identificacao || 'Nota ' + i.id }}</strong>
            <ul>
              @for (e of i.erros.length ? i.erros : [i.mensagem]; track $index) {
                <li>{{ e }}</li>
              }
            </ul>
          </li>
        }
      </ul>
    </mat-dialog-content>
    <mat-dialog-actions>
      <button mat-flat-button mat-dialog-close>Entendi</button>
    </mat-dialog-actions>
  `,
  styles: `
    .lista {
      list-style: none;
      margin: 0;
      padding: 0;
      > li {
        padding: 10px 0;
        border-bottom: 1px solid #eef0f3;
      }
      > li:last-child {
        border-bottom: 0;
      }
      ul {
        margin: 4px 0 0;
        padding-left: 18px;
        color: var(--erro);
        font-size: 13px;
      }
    }
  `,
})
export class ResultadoLoteDialog {
  protected readonly data = inject<DadosResultadoLote>(MAT_DIALOG_DATA);
  protected readonly falhas = this.data.resultado.itens.filter((i) => !i.sucesso);
}
