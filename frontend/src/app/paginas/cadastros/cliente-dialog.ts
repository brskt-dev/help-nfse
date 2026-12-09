import { Component, ElementRef, inject, OnInit, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatSnackBar } from '@angular/material/snack-bar';
import { RouterLink } from '@angular/router';
import { Api } from '../../core/api';
import { mensagemErro } from '../../core/formato';
import { Cliente } from '../../core/modelos';
import { CamposTomador, conferirFormulario, formTomador, limpar } from '../../compartilhado/formularios';

/** Cadastro/edição de cliente. Fecha devolvendo o cliente salvo. */
@Component({
  selector: 'app-cliente-dialog',
  imports: [ReactiveFormsModule, RouterLink, MatDialogModule, MatButtonModule, MatCheckboxModule, MatIconModule, CamposTomador],
  template: `
    <header mat-dialog-title class="dlg-topo">
      <div class="titulos">
        <h2>{{ data.id ? 'Editar cliente' : 'Novo cliente' }}</h2>
        <p>Alterações valem a partir do próximo mês aberto; notas já geradas não mudam.</p>
      </div>
      <button mat-icon-button mat-dialog-close class="fechar" aria-label="Fechar"><mat-icon>close</mat-icon></button>
    </header>
    <mat-dialog-content>
      <form [formGroup]="form" id="form-cliente" (ngSubmit)="salvar()" class="formulario">
        <app-campos-tomador [grupo]="$any(form.get('dados'))" />
        <div class="opcao">
          <mat-checkbox formControlName="issRetido">Retém o ISS</mat-checkbox>
          <small>
            Marque quando o cliente é substituto tributário e recolhe o ISS no lugar do prestador. Nesse caso, o serviço
            da nota precisa ter a alíquota do ISS.
          </small>
        </div>
        <div class="campo">
          <label for="cli-obs">Observações internas <span class="opcional">opcional</span></label>
          <textarea id="cli-obs" formControlName="observacoes" rows="2"></textarea>
        </div>
      </form>

      @if (cliente(); as c) {
        <section class="recorrencias">
          <h3>Recorrências</h3>
          @for (r of c.recorrencias; track r.id) {
            <a class="rec" [routerLink]="['/recorrencias', r.id]" mat-dialog-close>
              <mat-icon>event_repeat</mat-icon>
              <span class="nome">{{ r.identificacao }}</span>
              <span class="fraco">{{ r.servicoNome }}{{ r.ativa ? '' : ' · inativa' }}</span>
              <mat-icon class="seta">chevron_right</mat-icon>
            </a>
          } @empty {
            <p class="fraco">Nenhuma recorrência para este cliente.</p>
          }
        </section>
      }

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
      @if (cliente(); as c) {
        <button mat-button class="esquerda" type="button" (click)="alternarAtivo(c)">
          <mat-icon>{{ c.ativo ? 'block' : 'restart_alt' }}</mat-icon>
          {{ c.ativo ? 'Desativar' : 'Reativar' }}
        </button>
      }
      <button mat-stroked-button mat-dialog-close type="button">Cancelar</button>
      <button mat-flat-button type="submit" form="form-cliente" [disabled]="salvando()">Salvar</button>
    </mat-dialog-actions>
  `,
  styles: `
    .formulario {
      display: flex;
      flex-direction: column;
      gap: 16px;
    }
    .recorrencias {
      margin-top: 24px;
      padding-top: 20px;
      border-top: 1px solid var(--borda);
      h3 {
        font-size: 13px;
        font-weight: 600;
        margin: 0 0 8px;
      }
      p {
        margin: 0;
        font-size: 13px;
      }
    }
    .rec {
      display: flex;
      align-items: center;
      gap: 10px;
      padding: 8px 10px;
      margin: 0 -10px;
      border-radius: 8px;
      color: inherit;
      text-decoration: none;
      font-size: 13px;
      &:hover {
        background: var(--fundo-2);
      }
      .mat-icon {
        font-size: 18px;
        width: 18px;
        height: 18px;
        color: var(--texto-3);
      }
      .nome {
        font-weight: 500;
      }
      .seta {
        margin-left: auto;
      }
    }
    .erros-form {
      margin-top: 16px;
    }
  `,
})
export class ClienteDialog implements OnInit {
  protected readonly data = inject<{ id?: number | null }>(MAT_DIALOG_DATA);
  private readonly ref = inject(MatDialogRef<ClienteDialog, Cliente | undefined>);
  private readonly api = inject(Api);
  private readonly fb = inject(FormBuilder);
  private readonly snack = inject(MatSnackBar);
  private readonly el = inject(ElementRef<HTMLElement>);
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
    if (!conferirFormulario(this.form, this.el.nativeElement)) {
      this.erros.set(['Confira os campos destacados.']);
      return;
    }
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
