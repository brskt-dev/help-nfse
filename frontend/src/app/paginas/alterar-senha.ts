import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatSnackBar } from '@angular/material/snack-bar';
import { Auth } from '../core/auth';
import { mensagemErro } from '../core/formato';

@Component({
  selector: 'app-alterar-senha',
  imports: [FormsModule, MatDialogModule, MatButtonModule, MatIconModule],
  template: `
    <header mat-dialog-title class="dlg-topo">
      <div class="titulos"><h2>Alterar senha</h2></div>
      <button mat-icon-button mat-dialog-close class="fechar" aria-label="Fechar"><mat-icon>close</mat-icon></button>
    </header>
    <mat-dialog-content>
      <form id="form-senha" (ngSubmit)="salvar()" class="grade">
        <div class="campo">
          <label for="senha-atual">Senha atual</label>
          <input id="senha-atual" type="password" name="atual" [(ngModel)]="atual" required autocomplete="current-password" />
        </div>
        <div class="campo">
          <label for="senha-nova">Nova senha</label>
          <input id="senha-nova" type="password" name="nova" [(ngModel)]="nova" required minlength="10" autocomplete="new-password" />
          <small>Mínimo de 10 caracteres.</small>
        </div>
        @if (erros().length) {
          <div class="erros-form" role="alert">
            <mat-icon class="i-18">error</mat-icon>
            <ul>
              @for (e of erros(); track e) {
                <li>{{ e }}</li>
              }
            </ul>
          </div>
        }
      </form>
    </mat-dialog-content>
    <mat-dialog-actions>
      <button mat-stroked-button mat-dialog-close type="button">Cancelar</button>
      <button mat-flat-button form="form-senha" type="submit" [disabled]="salvando()">Salvar</button>
    </mat-dialog-actions>
  `,
})
export class AlterarSenhaDialog {
  private readonly auth = inject(Auth);
  private readonly ref = inject(MatDialogRef<AlterarSenhaDialog>);
  private readonly snack = inject(MatSnackBar);
  protected atual = '';
  protected nova = '';
  protected readonly erros = signal<string[]>([]);
  protected readonly salvando = signal(false);

  protected salvar(): void {
    this.salvando.set(true);
    this.auth.alterarSenha(this.atual, this.nova).subscribe({
      next: () => {
        this.snack.open('Senha alterada.');
        this.ref.close();
      },
      error: (e) => {
        const m = mensagemErro(e);
        this.erros.set([m.titulo, ...m.erros]);
        this.salvando.set(false);
      },
    });
  }
}
