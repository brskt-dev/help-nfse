import { Component, ElementRef, inject, OnInit, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatSnackBar } from '@angular/material/snack-bar';
import { Api } from '../../core/api';
import { mensagemErro } from '../../core/formato';
import { Servico } from '../../core/modelos';
import { ErroCampo } from '../../compartilhado/campo';
import { CamposServico, conferirFormulario, formServico, limpar } from '../../compartilhado/formularios';

/** Cadastro/edição de serviço (texto padrão da nota e parâmetros fiscais). */
@Component({
  selector: 'app-servico-dialog',
  imports: [ReactiveFormsModule, MatDialogModule, MatButtonModule, MatIconModule, CamposServico, ErroCampo],
  template: `
    <header mat-dialog-title class="dlg-topo">
      <div class="titulos">
        <h2>{{ data.id ? 'Editar serviço' : 'Novo serviço' }}</h2>
        <p>
          @if (servico(); as s) {
            Usado em {{ s.recorrencias }} {{ s.recorrencias === 1 ? 'recorrência ativa' : 'recorrências ativas' }}. Alterações valem a
            partir do próximo mês aberto.
          } @else {
            Texto padrão da nota e códigos fiscais, reaproveitados em cada recorrência.
          }
        </p>
      </div>
      <button mat-icon-button mat-dialog-close class="fechar" aria-label="Fechar"><mat-icon>close</mat-icon></button>
    </header>
    <mat-dialog-content>
      <form [formGroup]="form" id="form-servico" (ngSubmit)="salvar()" class="formulario">
        <div class="grade">
          <div class="campo">
            <label for="srv-nome">Nome do serviço</label>
            <input id="srv-nome" formControlName="nome" placeholder="Ex.: Monitoramento de alarme" autocomplete="off" />
            <small>Usado para escolher o serviço nas recorrências e notas avulsas. Não aparece na nota.</small>
            <app-erro-campo [controle]="form.get('nome')" mensagem="Informe o nome do serviço." />
          </div>
        </div>
        <app-campos-servico [grupo]="$any(form.get('dados'))" [mostrarIssRetido]="false" />
        <p class="nota-iss">
          <mat-icon>info</mat-icon>
          <span>
            A alíquota do ISS só vai na nota quando o cliente retém o ISS, o que é marcado no cadastro de cada cliente.
            Sem retenção, o sistema nacional usa a alíquota cadastrada pelo município.
          </span>
        </p>
      </form>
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
    </mat-dialog-content>
    <mat-dialog-actions>
      @if (servico(); as s) {
        <button mat-button class="esquerda" type="button" (click)="alternarAtivo(s)">
          <mat-icon>{{ s.ativo ? 'block' : 'restart_alt' }}</mat-icon>
          {{ s.ativo ? 'Desativar' : 'Reativar' }}
        </button>
      }
      <button mat-stroked-button mat-dialog-close type="button">Cancelar</button>
      <button mat-flat-button type="submit" form="form-servico" [disabled]="salvando()">Salvar</button>
    </mat-dialog-actions>
  `,
  styles: `
    .formulario {
      display: flex;
      flex-direction: column;
      gap: 16px;
    }
    .nota-iss {
      display: flex;
      align-items: flex-start;
      line-height: 1.5;
      gap: 6px;
      margin: 0;
      font-size: 12px;
      color: var(--texto-2);
      .mat-icon {
        font-size: 16px;
        width: 16px;
        height: 16px;
        color: var(--texto-3);
      }
    }
    .erros-form {
      margin-top: 16px;
    }
  `,
})
export class ServicoDialog implements OnInit {
  protected readonly data = inject<{ id?: number | null; municipioPadrao?: string | null }>(MAT_DIALOG_DATA);
  private readonly ref = inject(MatDialogRef<ServicoDialog, Servico | undefined>);
  private readonly api = inject(Api);
  private readonly fb = inject(FormBuilder);
  private readonly snack = inject(MatSnackBar);
  private readonly el = inject(ElementRef<HTMLElement>);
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
    if (!conferirFormulario(this.form, this.el.nativeElement)) {
      this.erros.set(['Confira os campos destacados.']);
      return;
    }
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
