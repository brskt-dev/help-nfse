import { Component, inject, OnInit, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSnackBar } from '@angular/material/snack-bar';
import { RouterLink } from '@angular/router';
import { Api } from '../../core/api';
import { mensagemErro } from '../../core/formato';
import { Cliente } from '../../core/modelos';
import { CamposTomador, formTomador, limpar } from '../../compartilhado/formularios';

/** Cadastro/edição de cliente. Fecha devolvendo o cliente salvo. */
@Component({
  selector: 'app-cliente-dialog',
  imports: [ReactiveFormsModule, RouterLink, MatDialogModule, MatButtonModule, MatCheckboxModule, MatFormFieldModule, MatInputModule, CamposTomador],
  template: `
    <h2 mat-dialog-title>{{ data.id ? 'Cliente' : 'Novo cliente' }}</h2>
    <mat-dialog-content>
      <form [formGroup]="form" id="form-cliente" (ngSubmit)="salvar()">
        <app-campos-tomador [grupo]="$any(form.get('dados'))" />
        <div class="linha-extra">
          <mat-checkbox formControlName="issRetido">Este cliente retém o ISS (substituto tributário)</mat-checkbox>
          <span class="selo-confirmar">confirmar</span>
        </div>
        <mat-form-field style="width: 100%">
          <mat-label>Observações internas</mat-label>
          <textarea matInput formControlName="observacoes" rows="2"></textarea>
        </mat-form-field>
      </form>
      @if (cliente(); as c) {
        <h3>Recorrências deste cliente</h3>
        @for (r of c.recorrencias; track r.id) {
          <a class="rec" [routerLink]="['/recorrencias', r.id]" mat-dialog-close>
            {{ r.identificacao }} <span class="suave pequeno">{{ r.servicoNome }}{{ r.ativa ? '' : ' · inativa' }}</span>
          </a>
        } @empty {
          <p class="suave pequeno">Nenhuma recorrência ainda.</p>
        }
        <p class="pequeno suave">Alterações no cliente valem para os próximos meses; meses já abertos e notas emitidas não mudam.</p>
      }
      @for (e of erros(); track e) {
        <div class="erro-texto pequeno">{{ e }}</div>
      }
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      @if (cliente(); as c) {
        <button mat-button (click)="alternarAtivo(c)" class="esq">{{ c.ativo ? 'Desativar' : 'Reativar' }}</button>
      }
      <button mat-button mat-dialog-close>Cancelar</button>
      <button mat-flat-button type="submit" form="form-cliente" [disabled]="salvando()">Salvar</button>
    </mat-dialog-actions>
  `,
  styles: `
    .linha-extra { display: flex; align-items: center; margin: 12px 0; }
    h3 { font-size: 15px; margin: 16px 0 6px; }
    .rec { display: block; padding: 4px 0; color: #0b4f9c; text-decoration: none; }
    .esq { margin-right: auto; }
  `,
})
export class ClienteDialog implements OnInit {
  protected readonly data = inject<{ id?: number | null }>(MAT_DIALOG_DATA);
  private readonly ref = inject(MatDialogRef<ClienteDialog, Cliente | undefined>);
  private readonly api = inject(Api);
  private readonly fb = inject(FormBuilder);
  private readonly snack = inject(MatSnackBar);
  protected readonly cliente = signal<Cliente | null>(null);
  protected readonly erros = signal<string[]>([]);
  protected readonly salvando = signal(false);
  protected readonly form = this.fb.group({
    dados: formTomador(this.fb),
    issRetido: [false],
    observacoes: [''],
  });

  ngOnInit(): void {
    if (this.data.id) this.api.cliente(this.data.id).subscribe((c) => this.preencher(c));
  }

  private preencher(c: Cliente): void {
    this.cliente.set(c);
    this.form.setControl('dados', formTomador(this.fb, c.dados));
    this.form.patchValue({ issRetido: c.issRetido, observacoes: c.observacoes ?? '' });
  }

  protected salvar(): void {
    const v = this.form.getRawValue();
    this.salvando.set(true);
    this.erros.set([]);
    this.api
      .salvarCliente(this.cliente()?.id ?? null, {
        dados: limpar(v.dados) as never,
        issRetido: !!v.issRetido,
        observacoes: v.observacoes || null,
        versao: this.cliente()?.versao ?? null,
      })
      .subscribe({
        next: (c) => {
          this.snack.open('Cliente salvo.');
          this.ref.close(c);
        },
        error: (e) => {
          const m = mensagemErro(e);
          this.erros.set([m.titulo, ...m.erros]);
          this.salvando.set(false);
        },
      });
  }

  protected alternarAtivo(c: Cliente): void {
    this.api.definirClienteAtivo(c.id, !c.ativo).subscribe(() => this.api.cliente(c.id).subscribe((x) => this.preencher(x)));
  }
}
