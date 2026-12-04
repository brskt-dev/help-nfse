import { Component, inject, OnInit, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSnackBar } from '@angular/material/snack-bar';
import { Api } from '../../core/api';
import { mensagemErro } from '../../core/formato';
import { Servico } from '../../core/modelos';
import { CamposServico, formServico, limpar } from '../../compartilhado/formularios';

/** Cadastro/edição de serviço (descrição padrão e parâmetros fiscais). */
@Component({
  selector: 'app-servico-dialog',
  imports: [ReactiveFormsModule, MatDialogModule, MatButtonModule, MatFormFieldModule, MatInputModule, CamposServico],
  template: `
    <h2 mat-dialog-title>{{ data.id ? 'Serviço' : 'Novo serviço' }}</h2>
    <mat-dialog-content>
      <form [formGroup]="form" id="form-servico" (ngSubmit)="salvar()">
        <mat-form-field style="width: 100%">
          <mat-label>Nome do serviço (para escolher nas recorrências)</mat-label>
          <input matInput formControlName="nome" placeholder="Ex.: Monitoramento de alarme" />
        </mat-form-field>
        <app-campos-servico [grupo]="$any(form.get('dados'))" [mostrarMarcadores]="true" [mostrarIssRetido]="false" />
      </form>
      <p class="pequeno suave">
        A retenção do ISS é definida no cadastro do cliente. Cada recorrência pode ter descrição própria; sem ela, usa a
        descrição padrão acima.
        @if (servico(); as s) {
          Usado em {{ s.recorrencias }} recorrência(s) ativa(s); alterações valem para os próximos meses.
        }
      </p>
      @for (e of erros(); track e) {
        <div class="erro-texto pequeno">{{ e }}</div>
      }
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      @if (servico(); as s) {
        <button mat-button (click)="alternarAtivo(s)" style="margin-right: auto">{{ s.ativo ? 'Desativar' : 'Reativar' }}</button>
      }
      <button mat-button mat-dialog-close>Cancelar</button>
      <button mat-flat-button type="submit" form="form-servico" [disabled]="salvando()">Salvar</button>
    </mat-dialog-actions>
  `,
})
export class ServicoDialog implements OnInit {
  protected readonly data = inject<{ id?: number | null; municipioPadrao?: string | null }>(MAT_DIALOG_DATA);
  private readonly ref = inject(MatDialogRef<ServicoDialog, Servico | undefined>);
  private readonly api = inject(Api);
  private readonly fb = inject(FormBuilder);
  private readonly snack = inject(MatSnackBar);
  protected readonly servico = signal<Servico | null>(null);
  protected readonly erros = signal<string[]>([]);
  protected readonly salvando = signal(false);
  protected readonly form = this.fb.group({
    nome: ['', Validators.required],
    dados: formServico(this.fb, null, this.data.municipioPadrao),
  });

  ngOnInit(): void {
    if (this.data.id) {
      this.api.servico(this.data.id).subscribe((s) => {
        this.servico.set(s);
        this.form.setControl('dados', formServico(this.fb, s.dados));
        this.form.patchValue({ nome: s.nome });
      });
    } else if (!this.data.municipioPadrao) {
      this.api.emissor().subscribe((e) => {
        const c = this.form.get('dados.codigoMunicipioPrestacao');
        if (c && !c.value && e.endereco.codigoMunicipio) c.setValue(e.endereco.codigoMunicipio);
      });
    }
  }

  protected salvar(): void {
    const v = this.form.getRawValue();
    this.salvando.set(true);
    this.erros.set([]);
    this.api
      .salvarServico(this.servico()?.id ?? null, {
        nome: v.nome ?? '',
        dados: { ...(limpar(v.dados) as object), issRetido: false } as never,
        versao: this.servico()?.versao ?? null,
      })
      .subscribe({
        next: (s) => {
          this.snack.open('Serviço salvo.');
          this.ref.close(s);
        },
        error: (e) => {
          const m = mensagemErro(e);
          this.erros.set([m.titulo, ...m.erros]);
          this.salvando.set(false);
        },
      });
  }

  protected alternarAtivo(s: Servico): void {
    this.api.definirServicoAtivo(s.id, !s.ativo).subscribe(() =>
      this.api.servico(s.id).subscribe((x) => this.servico.set(x)),
    );
  }
}
