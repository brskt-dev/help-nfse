import { Component, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { Router } from '@angular/router';
import { Auth } from '../../core/auth';
import { mensagemErro } from '../../core/formato';

@Component({
  selector: 'app-login',
  imports: [FormsModule, MatButtonModule, MatIconModule],
  template: `
    <main class="centro">
      <div class="marca">
        <span class="logo"><mat-icon>receipt_long</mat-icon></span>
        help-nfse
      </div>
      <form class="cartao" (ngSubmit)="entrar()">
        <div class="topo">
          <h1>Entrar</h1>
          <p>Organização e emissão das NFS-e recorrentes.</p>
        </div>
        <div class="campo">
          <label for="login-email">E-mail</label>
          <input id="login-email" name="email" type="email" [(ngModel)]="email" required autocomplete="username" />
        </div>
        <div class="campo">
          <label for="login-senha">Senha</label>
          <input id="login-senha" name="senha" type="password" [(ngModel)]="senha" required autocomplete="current-password" />
        </div>
        @if (erro()) {
          <div class="erros-form" role="alert"><mat-icon class="i-18">error</mat-icon> {{ erro() }}</div>
        }
        <button mat-flat-button type="submit" class="entrar" [disabled]="entrando()">Entrar</button>
      </form>
      <p class="sim"><mat-icon class="i-16">science</mat-icon> Ambiente de simulação: nenhuma nota fiscal real é emitida.</p>
    </main>
  `,
  styles: `
    .centro {
      min-height: calc(100dvh - var(--altura-aviso));
      display: flex;
      flex-direction: column;
      align-items: center;
      justify-content: center;
      gap: 20px;
      padding: 24px 16px;
    }
    .marca {
      display: flex;
      align-items: center;
      gap: 10px;
      font-weight: 600;
      font-size: 16px;
      .logo {
        display: grid;
        place-items: center;
        width: 32px;
        height: 32px;
        border-radius: 8px;
        background: var(--primaria);
        color: #fff;
        .mat-icon {
          font-size: 19px;
          width: 19px;
          height: 19px;
        }
      }
    }
    form {
      width: min(400px, 100%);
      display: flex;
      flex-direction: column;
      gap: 16px;
      padding: 28px;
      box-shadow: 0 1px 3px rgba(16, 24, 40, 0.06);
    }
    .topo {
      margin-bottom: 4px;
      h1 {
        margin: 0;
        font-size: 20px;
        font-weight: 600;
      }
      p {
        margin: 4px 0 0;
        color: var(--texto-2);
      }
    }
    .erros-form {
      align-items: center;
    }
    .entrar {
      height: 40px;
      margin-top: 4px;
    }
    .sim {
      display: flex;
      align-items: center;
      gap: 6px;
      margin: 0;
      font-size: 12px;
      color: var(--texto-2);
      .mat-icon {
        color: var(--sim);
      }
    }
  `,
})
export class LoginPagina implements OnInit {
  private readonly auth = inject(Auth);
  private readonly router = inject(Router);
  protected email = '';
  protected senha = '';
  protected readonly erro = signal<string | null>(null);
  protected readonly entrando = signal(false);

  ngOnInit(): void {
    this.auth.carregar().then(
      (s) => s.autenticado && this.router.navigateByUrl('/'),
      () => this.erro.set('Não foi possível contatar o servidor.'),
    );
  }

  protected async entrar(): Promise<void> {
    this.erro.set(null);
    this.entrando.set(true);
    try {
      await this.auth.entrar(this.email, this.senha);
      await this.router.navigateByUrl('/');
    } catch (e) {
      this.erro.set(mensagemErro(e).titulo);
    } finally {
      this.entrando.set(false);
    }
  }
}
