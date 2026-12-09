import { Component, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';

@Component({
  selector: 'app-ignorar',
  imports: [FormsModule, MatDialogModule, MatButtonModule, MatIconModule],
  template: `
    <header mat-dialog-title class="dlg-topo">
      <div class="titulos">
        <h2>Ignorar neste mês</h2>
        <p>{{ data.nome ? data.nome : data.quantidade + (data.quantidade === 1 ? ' nota' : ' notas') }}</p>
      </div>
      <button mat-icon-button [mat-dialog-close]="undefined" class="fechar" aria-label="Fechar"><mat-icon>close</mat-icon></button>
    </header>
    <mat-dialog-content>
      <p class="texto">Não será emitida neste mês. A recorrência continua ativa nos próximos meses e a linha pode ser restaurada.</p>
      <div class="campo">
        <label for="ign-motivo">Motivo <span class="opcional">opcional</span></label>
        <input id="ign-motivo" [(ngModel)]="motivo" maxlength="300" (keydown.enter)="confirmar()" />
      </div>
    </mat-dialog-content>
    <mat-dialog-actions>
      <button mat-stroked-button [mat-dialog-close]="undefined">Cancelar</button>
      <button mat-flat-button [mat-dialog-close]="motivo || null"><mat-icon>block</mat-icon> Ignorar</button>
    </mat-dialog-actions>
  `,
  styles: `
    .texto {
      margin: 0 0 16px;
      color: var(--texto-2);
    }
  `,
})
export class IgnorarDialog {
  protected readonly data = inject<{ quantidade: number; nome?: string }>(MAT_DIALOG_DATA);
  private readonly ref = inject(MatDialogRef<IgnorarDialog, string | null | undefined>);
  protected motivo = '';

  protected confirmar(): void {
    this.ref.close(this.motivo || null);
  }
}
